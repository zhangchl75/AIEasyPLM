using System.Data;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Repository.Interfaces;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ACLNController : ControllerBase
{
    private readonly IACLNRepository _repo;
    private readonly PlmDbContext _ctx;

    public ACLNController(IACLNRepository repo, PlmDbContext ctx)
    {
        _repo = repo;
        _ctx = ctx;
    }

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? tableName = null, [FromQuery] string? keyword = null)
    {
        var (items, total) = await _repo.GetPagedAsync(page, pageSize,
            x => (string.IsNullOrEmpty(tableName) || (x.tablename != null && x.tablename == tableName))
              && (string.IsNullOrEmpty(keyword) || (x.chname != null && x.chname.Contains(keyword))
                || (x.columnname != null && x.columnname.Contains(keyword))
                || (x.tablename != null && x.tablename.Contains(keyword))));
        return ApiResponse<object>.Ok(new { items, total, page, pageSize });
    }

    [AllowAnonymous]
    [HttpGet("table-config")]
    public async Task<ApiResponse<TableConfigDto>> GetTableConfig([FromQuery] string? tableName = null)
    {
        var name = tableName ?? "ACLN";
        var columns = await _ctx.ACLN
            .Where(a => a.tablename == name)
            .OrderBy(a => a.displayindex)
            .ToListAsync();
        return ApiResponse<TableConfigDto>.Ok(new TableConfigDto
        {
            TableName = name,
            Columns = columns.Select(c => new ColumnConfigDto
            {
                ColumnName = c.columnname ?? "",
                ChName = c.chname ?? c.columnname ?? "",
                EnName = c.enname,
                DisplayIndex = c.displayindex ?? 0,
                IsVisable = c.isvisable,
                IsReadonly = c.isreadonly,
                ColWidth = c.colwidth > 0 ? c.colwidth : 120,
                IsFix = c.isfix,
                IsNeed = c.IsNeed,
                DefaultValue = c.DefaultValue,
                IsKey = c.IsKey,
                RuleDisplay = c.RuleDisplay,
                RuleNo = c.RuleNo
            }).ToList()
        });
    }

    [HttpGet("tables")]
    public async Task<ApiResponse<List<string>>> GetTables()
    {
        var all = await _repo.GetAllAsync();
        var tables = all.Where(x => !string.IsNullOrEmpty(x.tablename))
                        .Select(x => x.tablename!)
                        .Distinct().OrderBy(t => t).ToList();
        return ApiResponse<List<string>>.Ok(tables);
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<ACLN>> GetById(string id)
    {
        var entity = await _repo.GetByIdAsync(id);
        return entity == null ? ApiResponse<ACLN>.Fail("Not found", 404) : ApiResponse<ACLN>.Ok(entity);
    }

    [HttpPost]
    public async Task<ApiResponse<ACLN>> Create([FromBody] ACLN entity)
    {
        await _repo.AddAsync(entity);
        await _repo.SaveChangesAsync();
        return ApiResponse<ACLN>.Ok(entity);
    }

    [HttpPatch("{id}")]
    public async Task<ApiResponse<ACLN>> PatchVisibility(string id, [FromBody] ACLN entity)
    {
        var existing = await _repo.GetByIdAsync(id);
        if (existing == null) return ApiResponse<ACLN>.Fail("Not found", 404);
        existing.isvisable = entity.isvisable;
        await _repo.UpdateAsync(existing);
        await _repo.SaveChangesAsync();
        return ApiResponse<ACLN>.Ok(existing);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<ACLN>> Update(string id, [FromBody] ACLN entity)
    {
        var existing = await _repo.GetByIdAsync(id);
        if (existing == null) return ApiResponse<ACLN>.Fail("Not found", 404);
        existing.tablename = entity.tablename;
        existing.columnname = entity.columnname;
        existing.chname = entity.chname;
        existing.enname = entity.enname;
        existing.displayindex = entity.displayindex;
        existing.isvisable = entity.isvisable;
        existing.isfix = entity.isfix;
        existing.isreadonly = entity.isreadonly;
        existing.colwidth = entity.colwidth;
        existing.RuleDisplay = entity.RuleDisplay;
        existing.RuleNo = entity.RuleNo;
        existing.IsNeed = entity.IsNeed;
        existing.IsNotNull = entity.IsNotNull;
        existing.IsKey = entity.IsKey;
        existing.DefaultValue = entity.DefaultValue;
        existing.DefaultSort = entity.DefaultSort;
        existing.remark = entity.remark;
        await _repo.UpdateAsync(existing);
        await _repo.SaveChangesAsync();
        return ApiResponse<ACLN>.Ok(existing);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<object>> Delete(string id)
    {
        var entity = await _repo.GetByIdAsync(id);
        if (entity == null) return ApiResponse<object>.Fail("Not found", 404);
        if (entity.IsNeed == true) return ApiResponse<object>.Fail("该字段为必填字段(IsNeed=1)，不允许删除", 400);
        await _repo.DeleteAsync(entity);
        await _repo.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { deleted = true });
    }

    /// <summary>Renumber all displayindex for a table sequentially (1,2,3...)</summary>
    [AllowAnonymous]
    [HttpPost("renumber")]
    public async Task<ApiResponse<object>> Renumber([FromBody] ReorderDto dto)
    {
        var items = await _ctx.ACLN
            .Where(a => a.tablename == dto.Id) // dto.Id = tableName here
            .OrderBy(a => a.displayindex)
            .ToListAsync();
        for (int i = 0; i < items.Count; i++) items[i].displayindex = i + 1;
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { updated = items.Count });
    }

    /// <summary>Reorder ACLN displayindex: move up or down</summary>
    [AllowAnonymous]
    [HttpPost("reorder")]
    public async Task<ApiResponse<object>> Reorder([FromBody] ReorderDto dto)
    {
        var current = await _repo.GetByIdAsync(dto.Id);
        if (current == null) return ApiResponse<object>.Fail("Not found", 404);

        var siblings = await _ctx.ACLN
            .Where(a => a.tablename == current.tablename && a.isvisable)
            .OrderBy(a => a.displayindex)
            .ToListAsync();

        var idx = siblings.FindIndex(a => a.ID == dto.Id);
        if (idx < 0) return ApiResponse<object>.Fail("Not in visible list", 400);

        int swapIdx = dto.Direction == "up" ? idx - 1 : idx + 1;
        if (swapIdx < 0 || swapIdx >= siblings.Count) return ApiResponse<object>.Fail("Cannot move", 400);

        // Swap displayindex
        var tmp = siblings[idx].displayindex ?? idx;
        siblings[idx].displayindex = siblings[swapIdx].displayindex ?? swapIdx;
        siblings[swapIdx].displayindex = tmp;
        await _repo.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { moved = true });
    }

    /// <summary>
    /// Import column definitions from MySQL table directly
    /// </summary>
    [AllowAnonymous]
    [HttpGet("import-columns")]
    public async Task<ApiResponse<List<ACLN>>> ImportColumns([FromQuery] string tableName)
    {
        // Get existing column names for this table in ACLN
        var existingCols = await _ctx.ACLN
            .Where(a => a.tablename == tableName)
            .Select(a => a.columnname)
            .ToListAsync();
        var existingSet = new HashSet<string>(existingCols.Where(c => c != null).Select(c => c!.ToLower()));

        using var cmd = _ctx.Database.GetDbConnection().CreateCommand();
        cmd.CommandText = "SELECT COLUMN_NAME, DATA_TYPE, COLUMN_COMMENT FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA='AIPLM' AND TABLE_NAME=@t ORDER BY ORDINAL_POSITION";
        var p = cmd.CreateParameter();
        p.ParameterName = "@t";
        p.Value = tableName;
        cmd.Parameters.Add(p);

        if (cmd.Connection is null) throw new InvalidOperationException("Database connection is null.");
        if (cmd.Connection.State != ConnectionState.Open)
            await cmd.Connection.OpenAsync();

        // ensure utf8mb4 for Chinese comments in INFORMATION_SCHEMA
        using var setNames = cmd.Connection.CreateCommand();
        setNames.CommandText = "SET NAMES utf8mb4";
        await setNames.ExecuteNonQueryAsync();

        var cols = new List<ACLN>();
        using var reader = await cmd.ExecuteReaderAsync();
        int idx = 0;
        while (await reader.ReadAsync())
        {
            var colName = reader.GetString(0);
            if (existingSet.Contains(colName.ToLower())) continue; // case-insensitive skip
            var dataType = reader.GetString(1);
            var comment = reader.IsDBNull(2) ? "" : reader.GetString(2);
            cols.Add(new ACLN
            {
                ID = $"{tableName} {colName}",
                tablename = tableName,
                columnname = colName,
                chname = string.IsNullOrEmpty(comment) ? colName : comment,
                displayindex = idx,
                isvisable = true,
                isfix = false,
                isreadonly = false,
                colwidth = dataType.Contains("text") || dataType.Contains("varchar") ? 200 : 120,
                RuleDisplay = idx < 5,
                RuleNo = idx < 5 ? idx : null,
                IsNeed = false,
                IsKey = false
            });
            idx++;
        }
        return ApiResponse<List<ACLN>>.Ok(cols);
    }

    /// <summary>
    /// Clean ACLN entries whose columns no longer exist in the actual database table
    /// </summary>
    [AllowAnonymous]
    [HttpDelete("clean-orphans")]
    public async Task<ApiResponse<object>> CleanOrphans([FromQuery] string tableName)
    {
        using var cmd = _ctx.Database.GetDbConnection().CreateCommand();
        cmd.CommandText = "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA='AIPLM' AND TABLE_NAME=@t";
        var p = cmd.CreateParameter();
        p.ParameterName = "@t";
        p.Value = tableName;
        cmd.Parameters.Add(p);

        if (cmd.Connection is null) throw new InvalidOperationException("Database connection is null.");
        if (cmd.Connection.State != ConnectionState.Open)
            await cmd.Connection.OpenAsync();

        var realCols = new HashSet<string>();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) realCols.Add(reader.GetString(0));
        reader.Close();

        var orphans = await _ctx.ACLN
            .Where(a => a.tablename == tableName && !realCols.Contains(a.columnname!))
            .ToListAsync();
        int cnt = orphans.Count;
        _ctx.ACLN.RemoveRange(orphans);
        await _ctx.SaveChangesAsync();

        return ApiResponse<object>.Ok(new { deleted = cnt, columns = orphans.Select(o => o.columnname) });
    }
}
