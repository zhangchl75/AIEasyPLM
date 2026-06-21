using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PLOGController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PLOGController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page=1,[FromQuery] int pageSize=20,
        [FromQuery] string? operationType=null,[FromQuery] string? objectClass=null)
    {
        var q = _ctx.PLOG.AsQueryable();
        if(!string.IsNullOrEmpty(operationType)) q = q.Where(x => x.OperationType == operationType);
        if(!string.IsNullOrEmpty(objectClass)) q = q.Where(x => x.ObjectClass == objectClass);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.OperationTime)
            .Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }

    [HttpGet("table-config")][AllowAnonymous]
    public async Task<ApiResponse<object>> GetTableConfig()
    {
        await ImportColumnsFromSchema("PLOG");
        var cols = await _ctx.ACLN.Where(a => a.tablename == "PLOG")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID,a.columnname,a.chname,a.isvisable,a.displayindex,a.colwidth,a.isfix,a.isreadonly })
            .ToListAsync();
        return ApiResponse<object>.Ok(new{ columns = cols });
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PLOG>> GetById(int id)
    {
        var e = await _ctx.PLOG.FindAsync(id);
        return e == null ? ApiResponse<PLOG>.Fail("Not found", 404) : ApiResponse<PLOG>.Ok(e);
    }

    [HttpGet("{id}/objects")]
    public async Task<ApiResponse<object>> GetLogObjects(int id)
    {
        var items = await _ctx.PLOGOBJ.Where(x => x.LogId == id).ToListAsync();
        return ApiResponse<object>.Ok(new{ items });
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
