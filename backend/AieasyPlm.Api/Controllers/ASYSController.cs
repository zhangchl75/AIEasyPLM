using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ASYSController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public ASYSController(PlmDbContext ctx) => _ctx = ctx;

    /// <summary>分页列表 + GroupName 分组筛选</summary>
    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? groupName = null, [FromQuery] string? keyword = null)
    {
        var q = _ctx.ASYS.AsQueryable();
        if (!string.IsNullOrEmpty(groupName))
            q = q.Where(x => x.GroupName == groupName);
        if (!string.IsNullOrEmpty(keyword))
            q = q.Where(x => (x.FKey != null && x.FKey.Contains(keyword))
                || (x.FKeyName != null && x.FKeyName.Contains(keyword))
                || (x.FValue != null && x.FValue.Contains(keyword))
                || (x.CateCode != null && x.CateCode.Contains(keyword)));
        var total = await q.CountAsync();
        var items = await q.OrderBy(x => x.GroupName).ThenBy(x => x.SortNo).ThenBy(x => x.LinesNo)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new AsysDto
            {
                Id = x.ID,
                LinesNo = x.LinesNo,
                SortNo = x.SortNo,
                CateCode = x.CateCode,
                GroupName = x.GroupName,
                FKey = x.FKey,
                FKeyName = x.FKeyName,
                FValue = x.FValue,
                IsRead = x.IsRead,
                IsCheck = x.IsCheck,
                FDesc = x.FDesc,
                IsVisible = x.IsVisible
            })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { items, total, page, pageSize });
    }

    /// <summary>按 FKey 取单个配置值</summary>
    [AllowAnonymous][HttpGet("value")]
    public async Task<ApiResponse<object>> GetValue([FromQuery] string key)
    {
        var item = await _ctx.ASYS.FirstOrDefaultAsync(x => x.FKey == key);
        if (item == null) return ApiResponse<object>.Ok(new { fkey = key, fvalue = "" });
        return ApiResponse<object>.Ok(new { fkey = item.FKey, fvalue = item.FValue ?? "" });
    }

    /// <summary>获取所有 GroupName 分组列表</summary>
    [HttpGet("groups")]
    public async Task<ApiResponse<List<string>>> GetGroups()
    {
        var groups = await _ctx.ASYS
            .Where(x => !string.IsNullOrEmpty(x.GroupName))
            .Select(x => x.GroupName!)
            .Distinct()
            .OrderBy(g => g)
            .ToListAsync();
        return ApiResponse<List<string>>.Ok(groups);
    }

    /// <summary>ACLN 列配置</summary>
    [HttpGet("table-config")]
    [AllowAnonymous]
    public async Task<ApiResponse<object>> GetTableConfig()
    {
        var cols = await _ctx.ACLN
            .Where(a => a.tablename == "ASYS")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID, a.columnname, a.chname, a.isvisable, a.displayindex, a.colwidth, a.isfix, a.isreadonly, a.RuleNo, a.RuleDisplay, a.ResultDisplay, a.IsNeed, a.IsNotNull, a.IsKey, a.IsHead, a.IsSum, a.IsChange, a.DefaultValue })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { columns = cols, tableName = "ASYS" });
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<AsysDto>> GetById(int id)
    {
        var e = await _ctx.ASYS.FindAsync(id);
        if (e == null) return ApiResponse<AsysDto>.Fail("Not found", 404);
        return ApiResponse<AsysDto>.Ok(MapToDto(e));
    }

    [HttpPost]
    public async Task<ApiResponse<AsysDto>> Create([FromBody] AsysDto dto)
    {
        var e = new ASYS
        {
            LinesNo = dto.LinesNo,
            SortNo = dto.SortNo,
            CateCode = dto.CateCode,
            GroupName = dto.GroupName,
            FKey = dto.FKey,
            FKeyName = dto.FKeyName,
            FValue = dto.FValue,
            IsRead = dto.IsRead,
            IsCheck = dto.IsCheck,
            FDesc = dto.FDesc,
            IsVisible = dto.IsVisible
        };
        _ctx.ASYS.Add(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<AsysDto>.Ok(MapToDto(e));
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<AsysDto>> Update(int id, [FromBody] AsysDto dto)
    {
        var e = await _ctx.ASYS.FindAsync(id);
        if (e == null) return ApiResponse<AsysDto>.Fail("Not found", 404);
        e.LinesNo = dto.LinesNo;
        e.SortNo = dto.SortNo;
        e.CateCode = dto.CateCode;
        e.GroupName = dto.GroupName;
        e.FKey = dto.FKey;
        e.FKeyName = dto.FKeyName;
        e.FValue = dto.FValue;
        e.IsRead = dto.IsRead;
        e.IsCheck = dto.IsCheck;
        e.FDesc = dto.FDesc;
        e.IsVisible = dto.IsVisible;
        await _ctx.SaveChangesAsync();
        return ApiResponse<AsysDto>.Ok(MapToDto(e));
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var e = await _ctx.ASYS.FindAsync(id);
        if (e == null) return ApiResponse<bool>.Fail("Not found", 404);
        _ctx.ASYS.Remove(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    private static AsysDto MapToDto(ASYS x) => new()
    {
        Id = x.ID,
        LinesNo = x.LinesNo,
        SortNo = x.SortNo,
        CateCode = x.CateCode,
        GroupName = x.GroupName,
        FKey = x.FKey,
        FKeyName = x.FKeyName,
        FValue = x.FValue,
        IsRead = x.IsRead,
        IsCheck = x.IsCheck,
        FDesc = x.FDesc,
        IsVisible = x.IsVisible
    };

}
