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
public class PDDIROBJVIEWController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDDIROBJVIEWController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] int? pddirId = null, [FromQuery] string? keyword = null,
        [FromQuery] string? objectClass = null)
    {
        var q = _ctx.PDDIROBJVIEW.AsQueryable();
        if (pddirId.HasValue)
            q = q.Where(x => x.PDDIRId == pddirId.Value);
        if (!string.IsNullOrEmpty(objectClass))
            q = q.Where(x => x.ObjectClass == objectClass);
        if (!string.IsNullOrEmpty(keyword))
            q = q.Where(x => (x.ObjectName != null && x.ObjectName.Contains(keyword))
                || (x.ObjectCode != null && x.ObjectCode.Contains(keyword)));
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
        await ImportColumnsFromSchema("PDDIROBJVIEW");
        var cols = await _ctx.ACLN
            .Where(a => a.tablename == "PDDIROBJVIEW")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID, a.columnname, a.chname, a.isvisable, a.displayindex, a.colwidth, a.isfix, a.isreadonly, a.RuleNo, a.RuleDisplay, a.ResultDisplay, a.IsNeed, a.IsNotNull, a.IsKey, a.IsHead, a.IsSum, a.IsChange })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { columns = cols });
    }

    private async Task ImportColumnsFromSchema(string tableName)
    {
        // 用数据库已有 ID 做精确查重
        var existingIds = new HashSet<string>(await _ctx.ACLN
            .Where(a => a.tablename == tableName)
            .Select(a => a.ID)
            .ToListAsync());
        int maxIdx = await _ctx.ACLN.Where(a => a.tablename == tableName).MaxAsync(a => (int?)a.displayindex) ?? 0;

        var conn = _ctx.Database.GetDbConnection();
        if (conn.State == ConnectionState.Open)
            await conn.CloseAsync();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT c.column_name, c.data_type, col_description((c.table_schema||'.'||c.table_name)::regclass, c.ordinal_position) FROM information_schema.columns c WHERE c.table_schema='public' AND c.table_name=LOWER(@t) ORDER BY c.ordinal_position";
        var p = cmd.CreateParameter();
        p.ParameterName = "@t";
        p.Value = tableName;
        cmd.Parameters.Add(p);

        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync();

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
}
