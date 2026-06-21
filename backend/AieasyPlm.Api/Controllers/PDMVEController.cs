using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PDMVEController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDMVEController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page=1,[FromQuery] int pageSize=20,[FromQuery] int? pdmatId=null)
    {
        var q = _ctx.PDMVE.AsQueryable();
        if(pdmatId.HasValue) q = q.Where(x => x.PDMATId == pdmatId.Value);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.CreateDate)
            .Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PDMVE>> GetById(int id)
    {
        var entity = await _ctx.PDMVE.FindAsync(id);
        return entity == null ? ApiResponse<PDMVE>.Fail("Not found", 404) : ApiResponse<PDMVE>.Ok(entity);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<PDMVE>> Update(int id, [FromBody] PDMVE dto)
    {
        var entity = await _ctx.PDMVE.FindAsync(id);
        if (entity == null) return ApiResponse<PDMVE>.Fail("Not found", 404);
        var userName = User.FindFirst("Account")?.Value ?? "";
        entity.Version = dto.Version;
        entity.State = dto.State;
        entity.UnitCode = dto.UnitCode;
        entity.GetType = dto.GetType;
        entity.QulityCode = dto.QulityCode;
        entity.GW = dto.GW;
        entity.NW = dto.NW;
        entity.Remark = dto.Remark;
        entity.ThumbnailId = dto.ThumbnailId;
        entity.C1 = dto.C1; entity.C2 = dto.C2; entity.C3 = dto.C3;
        entity.C4 = dto.C4; entity.C5 = dto.C5; entity.C6 = dto.C6;
        entity.C7 = dto.C7; entity.C8 = dto.C8; entity.C9 = dto.C9;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDMVE>.Ok(entity);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var entity = await _ctx.PDMVE.FindAsync(id);
        if (entity == null) return ApiResponse<bool>.Fail("Not found", 404);
        _ctx.PDMVE.Remove(entity);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }
}
