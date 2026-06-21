using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AieasyPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PDDIROBJController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDDIROBJController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] int? pddirId = null, [FromQuery] string? keyword = null,
        [FromQuery] int? objectId = null, [FromQuery] string? objectClass = null)
    {
        var q = _ctx.PDDIROBJ.AsQueryable();
        if (pddirId.HasValue)
            q = q.Where(x => x.PDDIRId == pddirId.Value);
        if (objectId.HasValue)
            q = q.Where(x => x.ObjectId == objectId.Value);
        if (!string.IsNullOrEmpty(objectClass))
            q = q.Where(x => x.ObjectClass == objectClass);
        if (!string.IsNullOrEmpty(keyword))
            q = q.Where(x => (x.ObjectClass != null && x.ObjectClass.Contains(keyword)));
        var total = await q.CountAsync();
        var items = await q.OrderBy(x => x.LinesNo).ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();
        return ApiResponse<object>.Ok(new { items, total, page, pageSize });
    }

    [HttpGet("table-config")]
    [AllowAnonymous]
    public async Task<ApiResponse<object>> GetTableConfig()
    {
        await ImportColumnsFromSchema("PDDIROBJ");
        var cols = await _ctx.ACLN
            .Where(a => a.tablename == "PDDIROBJ")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID, a.columnname, a.chname, a.isvisable, a.displayindex, a.colwidth, a.isfix, a.isreadonly, a.RuleNo, a.RuleDisplay, a.ResultDisplay, a.IsNeed, a.IsNotNull, a.IsKey, a.IsHead, a.IsSum, a.IsChange })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { columns = cols });
    }

    private async Task ImportColumnsFromSchema(string tableName)
    {
        // 先完成所有 EF 查询（避免与 raw SQL 共用连接冲突）
        var existingIds = new HashSet<string>(await _ctx.ACLN
            .Where(a => a.tablename == tableName)
            .Select(a => a.ID)
            .ToListAsync());
        int maxIdx = await _ctx.ACLN.Where(a => a.tablename == tableName).MaxAsync(a => (int?)a.displayindex) ?? 0;

        var conn = _ctx.Database.GetDbConnection();
        if (conn.State == ConnectionState.Open)
            await conn.CloseAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COLUMN_NAME, DATA_TYPE, COLUMN_COMMENT FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA='AIPLM' AND TABLE_NAME=@t ORDER BY ORDINAL_POSITION";
        var p = cmd.CreateParameter();
        p.ParameterName = "@t";
        p.Value = tableName;
        cmd.Parameters.Add(p);

        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync();

        using var setNames = conn.CreateCommand();
        setNames.CommandText = "SET NAMES utf8mb4";
        await setNames.ExecuteNonQueryAsync();

        using var reader = await cmd.ExecuteReaderAsync();
        int idx = maxIdx + 1;
        int added = 0;
        while (await reader.ReadAsync())
        {
            var colName = reader.GetString(0);
            var id = $"{tableName} {colName}";
            if (existingIds.Contains(id)) continue;
            var dataType = reader.GetString(1);
            var comment = reader.IsDBNull(2) ? "" : reader.GetString(2);
            _ctx.ACLN.Add(new ACLN
            {
                ID = id,
                tablename = tableName,
                columnname = colName,
                chname = string.IsNullOrEmpty(comment) ? colName : comment,
                displayindex = idx,
                isvisable = true,
                isfix = false,
                isreadonly = colName.Equals("Id", StringComparison.OrdinalIgnoreCase),
                colwidth = dataType.Contains("text") || dataType.Contains("varchar") ? 200 : 120,
                RuleDisplay = false,
                RuleNo = null,
                IsNeed = false,
                IsKey = colName.Equals("Id", StringComparison.OrdinalIgnoreCase)
            });
            idx++;
            added++;
        }
        reader.Close();
        if (added > 0) await _ctx.SaveChangesAsync();
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PDDIROBJ>> GetById(int id)
    {
        var e = await _ctx.PDDIROBJ.FindAsync(id);
        return e == null ? ApiResponse<PDDIROBJ>.Fail("Not found", 404) : ApiResponse<PDDIROBJ>.Ok(e);
    }

    [HttpPost]
    public async Task<ApiResponse<PDDIROBJ>> Create([FromBody] PDDIROBJ dto)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        dto.CreateDate = DateTime.Now;
        dto.Creator = userName;
        _ctx.PDDIROBJ.Add(dto);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDDIROBJ>.Ok(dto);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<PDDIROBJ>> Update(int id, [FromBody] PDDIROBJ dto)
    {
        var e = await _ctx.PDDIROBJ.FindAsync(id);
        if (e == null) return ApiResponse<PDDIROBJ>.Fail("Not found", 404);
        e.PDDIRId = dto.PDDIRId;
        e.ObjectClass = dto.ObjectClass;
        e.ObjectId = dto.ObjectId;
        e.ObjectVersion = dto.ObjectVersion;
        e.Remark = dto.Remark;
        e.LinesNo = dto.LinesNo;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDDIROBJ>.Ok(e);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var e = await _ctx.PDDIROBJ.FindAsync(id);
        if (e == null) return ApiResponse<bool>.Fail("Not found", 404);
        _ctx.PDDIROBJ.Remove(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }
}
