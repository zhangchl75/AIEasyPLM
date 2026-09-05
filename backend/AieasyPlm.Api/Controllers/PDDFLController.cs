using System.Text.Json;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PDDFLController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDDFLController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page=1,[FromQuery] int pageSize=20,[FromQuery] string? keyword=null)
    {
        var q = _ctx.PDDFL.AsQueryable();
        if(!string.IsNullOrEmpty(keyword))
            q = q.Where(x => (x.FileName!=null&&x.FileName.Contains(keyword))
                || (x.FileNo!=null&&x.FileNo.Contains(keyword)));
        var total = await q.CountAsync();
        var list = await q.OrderByDescending(x => x.CreateDate)
            .Skip((page-1)*pageSize).Take(pageSize)
            .Select(x => new { x.Id, x.FileNo, x.FileName, x.FileClassCode, x.CheckoutStatus, x.LastVersion, x.DirCode, x.ICode, x.CreateDate, x.Creator, x.Owner })
            .ToListAsync();
        // 批量查询 PDDVE 版本信息
        var ids = list.Select(x => x.Id).ToList();
        var veMap = await _ctx.PDDVE.Where(v => v.PDDFLId!=null && ids.Contains(v.PDDFLId.Value))
            .GroupBy(v => v.PDDFLId!.Value)
            .Select(g => new { PDDFLId = g.Key, Version = g.Max(v => v.Version), State = g.OrderByDescending(v => v.Id).Select(v => v.State).FirstOrDefault() })
            .ToDictionaryAsync(x => x.PDDFLId);
        var items = list.Select(x => new {
            x.Id, x.FileNo, x.FileName, x.FileClassCode, x.CheckoutStatus,
            lastVersion = veMap.ContainsKey(x.Id) ? veMap[x.Id].Version : x.LastVersion,
            x.DirCode, x.ICode, x.CreateDate, x.Creator, x.Owner,
            state = veMap.ContainsKey(x.Id) ? veMap[x.Id].State : null
        });
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PDDFL>> GetById(int id)
    {
        var entity = await _ctx.PDDFL.FindAsync(id);
        return entity == null ? ApiResponse<PDDFL>.Fail("Not found", 404) : ApiResponse<PDDFL>.Ok(entity);
    }

    [HttpPost]
    public async Task<ApiResponse<PDDFL>> Create([FromBody] PDDFL dto)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        if (string.IsNullOrWhiteSpace(dto.FileName) && string.IsNullOrWhiteSpace(dto.FileNo))
            return ApiResponse<PDDFL>.Fail("FileName 或 FileNo 至少填写一个", 400);
        dto.CreateDate = DateTime.Now;
        dto.Creator = userName;
        dto.LastVersion = "A1.0";
        dto.FileNo ??= dto.FileName;
        dto.FileName ??= dto.FileNo;
        // 检查同名文件（含扩展名）是否已存在
        if (!string.IsNullOrWhiteSpace(dto.FileName))
        {
            var exists = await _ctx.PDDFL.AnyAsync(x => x.FileName == dto.FileName);
            if (exists)
                return ApiResponse<PDDFL>.Fail($"文件名 \"{dto.FileName}\" 已存在，无法重复保存", 400);
        }
        _ctx.PDDFL.Add(dto);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDDFL>.Ok(dto);
    }

    /// <summary>
    /// 新增文档（含文件版本 + 目录关联），一个事务内完成 PDDFL + PDDVE + PDDIROBJ
    /// </summary>
    [HttpPost("with-file")]
    [RequestSizeLimit(50_000_000)]
    public async Task<ApiResponse<object>> CreateWithFile(
        [FromForm] IFormFile? file,
        [FromForm] string? FileName,
        [FromForm] string? FileNo,
        [FromForm] string? FileClassCode,
        [FromForm] string? Owner,
        [FromForm] string? DirCode,
        [FromForm] int? PDDIRId,
        [FromForm] string? Remark,
        [FromForm] string? ExtraProperties)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        if (string.IsNullOrWhiteSpace(FileName) && string.IsNullOrWhiteSpace(FileNo))
            return ApiResponse<object>.Fail("FileName 或 FileNo 至少填写一个", 400);

        // 解析 PDCNT 映射的额外属性
        Dictionary<string, string>? extraProps = null;
        if (!string.IsNullOrWhiteSpace(ExtraProperties))
        {
            try { extraProps = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(ExtraProperties); } catch { }
        }

        await using var tx = await _ctx.Database.BeginTransactionAsync();
        try
        {
            // 1. 创建 PDDFL
            var doc = new PDDFL
            {
                FileName = FileName ?? file?.FileName ?? FileNo,
                FileNo = FileNo ?? FileName ?? file?.FileName,
                FileClassCode = FileClassCode,
                Owner = Owner,
                DirCode = DirCode,
                CheckoutStatus = false,
                LastVersion = "A1.0",
                Creator = userName,
                CreateDate = DateTime.Now,
                Remark = Remark
            };

            // 同名文件检查
            if (!string.IsNullOrWhiteSpace(doc.FileName))
            {
                var exists = await _ctx.PDDFL.AnyAsync(x => x.FileName == doc.FileName);
                if (exists) return ApiResponse<object>.Fail($"文件名 \"{doc.FileName}\" 已存在，无法重复保存", 400);
            }

            _ctx.PDDFL.Add(doc);
            await _ctx.SaveChangesAsync();

            // 1.5 应用 PDCNT 映射的 SW 属性（AllowImportFileAttr=1 时）
            if (extraProps != null && extraProps.Count > 0)
            {
                var validColumns = await _ctx.ACLN
                    .Where(a => a.tablename == "PDDFL" && a.columnname != null)
                    .Select(a => a.columnname!)
                    .ToListAsync();
                var entry = _ctx.Entry(doc);
                foreach (var kv in extraProps)
                {
                    if (string.IsNullOrEmpty(kv.Value)) continue;
                    var col = validColumns.FirstOrDefault(c =>
                        c.Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
                    if (col == null) continue;
                    try
                    {
                        var prop = entry.Property(col);
                        if (prop != null && prop.Metadata.ClrType == typeof(string))
                            prop.CurrentValue = kv.Value;
                        else if (prop != null)
                            prop.CurrentValue = Convert.ChangeType(kv.Value, prop.Metadata.ClrType);
                    }
                    catch { }
                }
                await _ctx.SaveChangesAsync();
            }

            // 2. 创建 PDDVE 版本
            var ver = new PDDVE
            {
                PDDFLId = doc.Id,
                Version = "A1.0",
                FileName = doc.FileName,
                State = "PDM_STATE1",
                Creator = userName,
                CreateDate = DateTime.Now,
                LastWriteTime = DateTime.Now
            };
            if (file != null && file.Length > 0)
            {
                using var ms = new MemoryStream();
                await file.CopyToAsync(ms);
                ver.FileContent = ms.ToArray();
                ver.FileSize = (int)file.Length;
                ver.FileName ??= file.FileName;
            }
            _ctx.PDDVE.Add(ver);
            await _ctx.SaveChangesAsync();

            // 3. 创建 PDDIROBJ 目录关联
            if (PDDIRId.HasValue && PDDIRId.Value > 0)
            {
                _ctx.PDDIROBJ.Add(new PDDIROBJ
                {
                    PDDIRId = PDDIRId.Value,
                    ObjectClass = "PDDFL",
                    ObjectId = doc.Id,
                    ObjectVersion = "A1.0",
                    Creator = userName,
                    CreateDate = DateTime.Now
                });
                await _ctx.SaveChangesAsync();
            }

            await tx.CommitAsync();
            return ApiResponse<object>.Ok(new { DocId = doc.Id, VerId = ver.Id });
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            var inner = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
            return ApiResponse<object>.Fail($"保存失败: {inner}", 500);
        }
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<PDDFL>> Update(int id, [FromBody] PDDFL dto)
    {
        var entity = await _ctx.PDDFL.FindAsync(id);
        if (entity == null) return ApiResponse<PDDFL>.Fail("Not found", 404);
        var userName = User.FindFirst("Account")?.Value ?? "";
        entity.FileNo = dto.FileNo;
        entity.FileName = dto.FileName;
        entity.FileClassCode = dto.FileClassCode;
        entity.CheckoutStatus = dto.CheckoutStatus;
        entity.ICode = dto.ICode;
        entity.DirCode = dto.DirCode;
        entity.Owner = dto.Owner;
        entity.Remark = dto.Remark;
        entity.C1 = dto.C1; entity.C2 = dto.C2; entity.C3 = dto.C3;
        entity.C4 = dto.C4; entity.C5 = dto.C5; entity.C6 = dto.C6;
        entity.C7 = dto.C7; entity.C8 = dto.C8; entity.C9 = dto.C9;
        entity.UpdateDate = DateTime.Now;
        entity.Updator = userName;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDDFL>.Ok(entity);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var entity = await _ctx.PDDFL.FindAsync(id);
        if (entity == null) return ApiResponse<bool>.Fail("Not found", 404);
        // 同时删除关联的 PDDVE 版本记录
        var versions = await _ctx.PDDVE.Where(v => v.PDDFLId == id).ToListAsync();
        _ctx.PDDVE.RemoveRange(versions);
        _ctx.PDDFL.Remove(entity);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }
}
