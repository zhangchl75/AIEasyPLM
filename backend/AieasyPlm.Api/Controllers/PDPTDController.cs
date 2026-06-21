using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PDPTDController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDPTDController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page=1,[FromQuery] int pageSize=9999,
        [FromQuery] int? pdmatId=null,[FromQuery] string? pdmatVersion=null,
        [FromQuery] int? pddflId=null,[FromQuery] string? pddflVersion=null)
    {
        var q = _ctx.PDPTD.AsQueryable();
        if(pdmatId.HasValue) q = q.Where(x => x.PDMATId == pdmatId.Value);
        if(!string.IsNullOrEmpty(pdmatVersion)) q = q.Where(x => x.PDMATVersion == pdmatVersion);
        if(pddflId.HasValue) q = q.Where(x => x.PDDFLId == pddflId.Value);
        if(!string.IsNullOrEmpty(pddflVersion)) q = q.Where(x => x.PDDFLVersion == pddflVersion);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.Id)
            .Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }

    [HttpGet("table-config")][AllowAnonymous]
    public async Task<ApiResponse<object>> GetTableConfig()
    {
        await ImportColumnsFromSchema("PDPTD");
        var cols = await _ctx.ACLN.Where(a => a.tablename == "PDPTD")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID,a.columnname,a.chname,a.isvisable,a.displayindex,a.colwidth,a.isfix,a.isreadonly,a.RuleNo,a.RuleDisplay,a.ResultDisplay,a.IsNeed,a.IsNotNull,a.IsKey,a.IsHead,a.IsSum,a.IsChange })
            .ToListAsync();
        return ApiResponse<object>.Ok(new{ columns = cols });
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PDPTD>> GetById(int id)
    {
        var e = await _ctx.PDPTD.FindAsync(id);
        return e == null ? ApiResponse<PDPTD>.Fail("Not found", 404) : ApiResponse<PDPTD>.Ok(e);
    }

    [HttpPost]
    public async Task<ApiResponse<PDPTD>> Create([FromBody] PDPTD dto)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        dto.CreateDate = DateTime.Now;
        dto.Creator = userName;
        _ctx.PDPTD.Add(dto);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDPTD>.Ok(dto);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<PDPTD>> Update(int id, [FromBody] PDPTD dto)
    {
        var e = await _ctx.PDPTD.FindAsync(id);
        if(e == null) return ApiResponse<PDPTD>.Fail("Not found", 404);

        e.PDMVEId = dto.PDMVEId;
        e.PDDVEId = dto.PDDVEId;
        e.PDMATId = dto.PDMATId;
        e.PDMATVersion = dto.PDMATVersion;
        e.PDDFLId = dto.PDDFLId;
        e.PDDFLVersion = dto.PDDFLVersion;
        e.PartDocType = dto.PartDocType;
        e.CreateDate = dto.CreateDate;
        e.Creator = dto.Creator;
        e.DocName = dto.DocName;
        e.IsShowDetail = dto.IsShowDetail;
        e.Remark = dto.Remark;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDPTD>.Ok(e);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var e = await _ctx.PDPTD.FindAsync(id);
        if(e == null) return ApiResponse<bool>.Fail("Not found", 404);
        _ctx.PDPTD.Remove(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    private async Task ImportColumnsFromSchema(string tableName)
    {
        var existingIds = new HashSet<string>(await _ctx.ACLN.Where(a => a.tablename == tableName).Select(a => a.ID).ToListAsync());
        int maxIdx = await _ctx.ACLN.Where(a => a.tablename == tableName).MaxAsync(a => (int?)a.displayindex) ?? 0;
        var conn = _ctx.Database.GetDbConnection();
        if(conn.State == ConnectionState.Open) await conn.CloseAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COLUMN_NAME,DATA_TYPE,COLUMN_COMMENT FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA='AIPLM' AND TABLE_NAME=@t ORDER BY ORDINAL_POSITION";
        var p = cmd.CreateParameter(); p.ParameterName = "@t"; p.Value = tableName; cmd.Parameters.Add(p);
        if(conn.State != ConnectionState.Open) await conn.OpenAsync();
        using var setNames = conn.CreateCommand(); setNames.CommandText = "SET NAMES utf8mb4"; await setNames.ExecuteNonQueryAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        int idx = maxIdx + 1, added = 0;
        while(await reader.ReadAsync())
        {
            var colName = reader.GetString(0);
            var id = $"{tableName} {colName}";
            if(existingIds.Contains(id)) continue;
            var dataType = reader.GetString(1);
            var comment = reader.IsDBNull(2) ? "" : reader.GetString(2);
            _ctx.ACLN.Add(new ACLN{ ID=id,tablename=tableName,columnname=colName,chname=string.IsNullOrEmpty(comment)?colName:comment,
                displayindex=idx,isvisable=true,isfix=false,isreadonly=colName.Equals("Id",StringComparison.OrdinalIgnoreCase),
                colwidth=dataType.Contains("text")||dataType.Contains("varchar")?200:120,RuleDisplay=false,RuleNo=null,IsNeed=false,IsKey=false });
            idx++; added++;
        }
        reader.Close(); if(added > 0) await _ctx.SaveChangesAsync();
    }
}
