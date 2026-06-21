using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PDDVEController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDDVEController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page=1,[FromQuery] int pageSize=20,[FromQuery] int? pddflId=null)
    {
        var q = _ctx.PDDVE.AsQueryable();
        if(pddflId.HasValue) q = q.Where(x => x.PDDFLId == pddflId.Value);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.CreateDate)
            .Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PDDVE>> GetById(int id)
    {
        var entity = await _ctx.PDDVE.FindAsync(id);
        return entity == null ? ApiResponse<PDDVE>.Fail("Not found", 404) : ApiResponse<PDDVE>.Ok(entity);
    }

    [HttpPost]
    [RequestSizeLimit(50_000_000)] // 50MB
    public async Task<ApiResponse<PDDVE>> Create(
        [FromForm] IFormFile? file,
        [FromForm] string? PddflId,
        [FromForm] string? Version, [FromForm] string? VersionCode,
        [FromForm] string? FileName, [FromForm] string? FilePath,
        [FromForm] string? State,
        [FromForm] string? Creator,
        [FromForm] string? Remark)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        var ver = Version ?? VersionCode;
        var fn = FileName ?? FilePath;
        var entity = new PDDVE
        {
            // PDDFLId — 新增页面中保存获得的 PDDFL 的 ID（前端传入）
            PDDFLId = int.TryParse(PddflId, out var pid) ? pid : null,
            // Version — 默认 "A1.0"
            Version = !string.IsNullOrWhiteSpace(ver) ? ver : "A1.0",
            // FileName — 选择的文件名（含扩展名），优先取显式传入的，其次取 file 原始名
            FileName = !string.IsNullOrWhiteSpace(fn) ? fn : file?.FileName,
            // State — 默认 "PDM_STATE1"
            State = !string.IsNullOrWhiteSpace(State) ? State : "PDM_STATE1",
            // LastWriteTime — 当前时间
            LastWriteTime = DateTime.Now,
            // Creator / CreateDate — 系统自动填入（规则：creator-createdate-default-rule）
            Creator = Creator ?? userName,
            CreateDate = DateTime.Now,
            Remark = Remark,
            ThumbnailId = null
        };

        if (file != null && file.Length > 0)
        {
            using var ms = new MemoryStream();
            file.CopyTo(ms);
            entity.FileContent = ms.ToArray();
            entity.FileSize = (int)file.Length;
            entity.FileName ??= file.FileName;
        }

        _ctx.PDDVE.Add(entity);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDDVE>.Ok(entity);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<PDDVE>> Update(int id, [FromBody] PDDVE dto)
    {
        var entity = await _ctx.PDDVE.FindAsync(id);
        if (entity == null) return ApiResponse<PDDVE>.Fail("Not found", 404);
        var userName = User.FindFirst("Account")?.Value ?? "";
        entity.Version = dto.Version;
        entity.FileName = dto.FileName;
        entity.State = dto.State;
        entity.Remark = dto.Remark;
        entity.ThumbnailId = dto.ThumbnailId;
        entity.C1 = dto.C1; entity.C2 = dto.C2; entity.C3 = dto.C3;
        entity.C4 = dto.C4; entity.C5 = dto.C5; entity.C6 = dto.C6;
        entity.C7 = dto.C7; entity.C8 = dto.C8; entity.C9 = dto.C9;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDDVE>.Ok(entity);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var entity = await _ctx.PDDVE.FindAsync(id);
        if (entity == null) return ApiResponse<bool>.Fail("Not found", 404);
        _ctx.PDDVE.Remove(entity);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }
}
