using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PDMATController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDMATController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page=1,[FromQuery] int pageSize=20,[FromQuery] string? keyword=null)
    {
        var q = _ctx.PDMAT.AsQueryable();
        if(!string.IsNullOrEmpty(keyword))
            q = q.Where(x => (x.IName!=null&&x.IName.Contains(keyword))
                || (x.ICode!=null&&x.ICode.Contains(keyword)));
        var total = await q.CountAsync();
        var list = await q.OrderByDescending(x => x.CreateDate)
            .Skip((page-1)*pageSize).Take(pageSize)
            .Select(x => new { x.Id, x.ICode, x.IName, x.IType, x.DirCode, x.LastVersion, x.CheckoutStatus, x.CreateDate, x.Creator, x.Owner })
            .ToListAsync();
        var ids = list.Select(x => x.Id).ToList();
        var veMap = await _ctx.PDMVE.Where(v => v.PDMATId!=null && ids.Contains(v.PDMATId.Value))
            .GroupBy(v => v.PDMATId!.Value)
            .Select(g => new { PDMATId = g.Key, Version = g.Max(v => v.Version), State = g.OrderByDescending(v => v.Id).Select(v => v.State).FirstOrDefault() })
            .ToDictionaryAsync(x => x.PDMATId);
        var items = list.Select(x => new {
            x.Id, x.ICode, x.IName, x.IType, x.DirCode,
            lastVersion = veMap.ContainsKey(x.Id) ? veMap[x.Id].Version : x.LastVersion,
            x.CheckoutStatus, x.CreateDate, x.Creator, x.Owner,
            state = veMap.ContainsKey(x.Id) ? veMap[x.Id].State : null
        });
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }

    [HttpPost("with-part")]
    public async Task<ApiResponse<object>> CreateWithPart(
        [FromForm] string? ICode,
        [FromForm] string? IName,
        [FromForm] string? IType,
        [FromForm] string? Owner,
        [FromForm] string? DirCode,
        [FromForm] int? PDDIRId,
        [FromForm] string? Remark)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        if (string.IsNullOrWhiteSpace(IName) && string.IsNullOrWhiteSpace(ICode))
            return ApiResponse<object>.Fail("IName 或 ICode 至少填写一个", 400);

        await using var tx = await _ctx.Database.BeginTransactionAsync();
        try
        {
            // 1. PDMAT
            var part = new PDMAT
            {
                ICode = ICode ?? IName,
                IName = IName ?? ICode,
                IType = IType,
                Owner = Owner,
                DirCode = DirCode,
                CheckoutStatus = false,
                LastVersion = "A1.0",
                Creator = userName,
                CreateDate = DateTime.Now,
                Remark = Remark
            };

            // 同名检查
            if (!string.IsNullOrWhiteSpace(part.IName))
            {
                var exists = await _ctx.PDMAT.AnyAsync(x => x.IName == part.IName);
                if (exists) return ApiResponse<object>.Fail($"零部件名称 \"{part.IName}\" 已存在，无法重复保存", 400);
            }

            _ctx.PDMAT.Add(part);
            await _ctx.SaveChangesAsync();

            // 2. PDMVE 版本
            var ver = new PDMVE
            {
                PDMATId = part.Id,
                Version = "A1.0",
                State = "PDM_STATE1",
                Creator = userName,
                CreateDate = DateTime.Now
            };
            _ctx.PDMVE.Add(ver);
            await _ctx.SaveChangesAsync();

            // 3. PDDIROBJ 目录关联
            if (PDDIRId.HasValue && PDDIRId.Value > 0)
            {
                _ctx.PDDIROBJ.Add(new PDDIROBJ
                {
                    PDDIRId = PDDIRId.Value,
                    ObjectClass = "PDMAT",
                    ObjectId = part.Id,
                    ObjectVersion = "A1.0",
                    Creator = userName,
                    CreateDate = DateTime.Now
                });
                await _ctx.SaveChangesAsync();
            }

            await tx.CommitAsync();
            return ApiResponse<object>.Ok(new { PartId = part.Id, VerId = ver.Id });
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            var inner = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
            return ApiResponse<object>.Fail($"保存失败: {inner}", 500);
        }
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PDMAT>> GetById(int id)
    {
        var entity = await _ctx.PDMAT.FindAsync(id);
        return entity == null ? ApiResponse<PDMAT>.Fail("Not found", 404) : ApiResponse<PDMAT>.Ok(entity);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<PDMAT>> Update(int id, [FromBody] PDMAT dto)
    {
        var entity = await _ctx.PDMAT.FindAsync(id);
        if (entity == null) return ApiResponse<PDMAT>.Fail("Not found", 404);
        var userName = User.FindFirst("Account")?.Value ?? "";
        entity.ICode = dto.ICode;
        entity.IName = dto.IName;
        entity.IType = dto.IType;
        entity.DirCode = dto.DirCode;
        entity.Owner = dto.Owner;
        entity.CheckoutStatus = dto.CheckoutStatus;
        entity.LastVersion = dto.LastVersion;
        entity.Remark = dto.Remark;
        entity.C1 = dto.C1; entity.C2 = dto.C2; entity.C3 = dto.C3;
        entity.C4 = dto.C4; entity.C5 = dto.C5; entity.C6 = dto.C6;
        entity.C7 = dto.C7; entity.C8 = dto.C8; entity.C9 = dto.C9;
        entity.UpdateDate = DateTime.Now;
        entity.Updator = userName;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDMAT>.Ok(entity);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var entity = await _ctx.PDMAT.FindAsync(id);
        if (entity == null) return ApiResponse<bool>.Fail("Not found", 404);
        var versions = await _ctx.PDMVE.Where(v => v.PDMATId == id).ToListAsync();
        _ctx.PDMVE.RemoveRange(versions);
        _ctx.PDMAT.Remove(entity);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }
}
