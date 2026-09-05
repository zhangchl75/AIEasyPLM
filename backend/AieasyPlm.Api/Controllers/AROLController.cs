using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace AieasyPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AROLController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public AROLController(PlmDbContext ctx) => _ctx = ctx;

    private string CurrentUser => User.FindFirst(ClaimTypes.Name)?.Value ?? "system";

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null)
    {
        var q = _ctx.AROL.AsQueryable();
        if (!string.IsNullOrEmpty(keyword))
            q = q.Where(x => (x.RoleCode != null && x.RoleCode.Contains(keyword))
                || (x.RoleName != null && x.RoleName.Contains(keyword)));
        var total = await q.CountAsync();
        var items = await q.OrderBy(x => x.RoleCode)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();
        return ApiResponse<object>.Ok(new { items, total, page, pageSize });
    }

    [HttpGet("{roleCode}")]
    public async Task<ApiResponse<AROL>> GetById(string roleCode)
    {
        var entity = await _ctx.AROL.FindAsync(roleCode);
        if (entity == null) return ApiResponse<AROL>.Fail("角色不存在");
        return ApiResponse<AROL>.Ok(entity);
    }

    [HttpPost]
    public async Task<ApiResponse<AROL>> Create([FromBody] AROL dto)
    {
        if (string.IsNullOrWhiteSpace(dto.RoleCode))
            return ApiResponse<AROL>.Fail("角色编码不能为空");
        if (string.IsNullOrWhiteSpace(dto.RoleName))
            return ApiResponse<AROL>.Fail("角色名称不能为空");

        var exists = await _ctx.AROL.AnyAsync(x => x.RoleCode == dto.RoleCode);
        if (exists) return ApiResponse<AROL>.Fail("角色编码已存在");

        dto.State ??= "1";
        dto.RType ??= "1";
        dto.Creator = CurrentUser;
        dto.CreateDate = DateTime.Now;

        _ctx.AROL.Add(dto);
        await _ctx.SaveChangesAsync();
        return ApiResponse<AROL>.Ok(dto);
    }

    [HttpPut("{roleCode}")]
    public async Task<ApiResponse<AROL>> Update(string roleCode, [FromBody] AROL dto)
    {
        var entity = await _ctx.AROL.FindAsync(roleCode);
        if (entity == null) return ApiResponse<AROL>.Fail("角色不存在");

        entity.RoleName = dto.RoleName ?? entity.RoleName;
        entity.RoleDesc = dto.RoleDesc ?? entity.RoleDesc;
        entity.RoleGroup = dto.RoleGroup ?? entity.RoleGroup;
        entity.State = dto.State ?? entity.State;
        entity.RType = dto.RType ?? entity.RType;
        entity.Remark = dto.Remark ?? entity.Remark;

        await _ctx.SaveChangesAsync();
        return ApiResponse<AROL>.Ok(entity);
    }

    [HttpDelete("{roleCode}")]
    public async Task<ApiResponse<bool>> Delete(string roleCode)
    {
        var entity = await _ctx.AROL.FindAsync(roleCode);
        if (entity == null) return ApiResponse<bool>.Fail("角色不存在");
        _ctx.AROL.Remove(entity);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    [HttpGet("table-config")]
    [AllowAnonymous]
    public async Task<ApiResponse<object>> GetTableConfig()
    {
        await ImportColumnsFromSchema("AROL");

        var cols = await _ctx.ACLN
            .Where(a => a.tablename == "AROL")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID, a.columnname, a.chname, a.isvisable, a.displayindex, a.colwidth, a.isfix, a.isreadonly, a.RuleNo, a.RuleDisplay, a.ResultDisplay, a.IsNeed, a.IsNotNull, a.IsKey, a.IsHead, a.IsSum, a.IsChange })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { columns = cols });
    }

    private async Task ImportColumnsFromSchema(string tableName)
    {
        try
        {
            int existingCount = await _ctx.ACLN.Where(a => a.tablename == tableName).CountAsync();
            if (existingCount > 0) return;

            // 用 EF Core 原生 SQL 查询 information_schema，避免连接切换问题
            var sql = $"SELECT c.column_name AS \"COLUMN_NAME\", c.data_type AS \"DATA_TYPE\", col_description((c.table_schema||'.'||c.table_name)::regclass, c.ordinal_position) AS \"COLUMN_COMMENT\" FROM information_schema.columns c WHERE c.table_schema='public' AND c.table_name=LOWER('{tableName}') ORDER BY c.ordinal_position";
            var cols = await _ctx.Database.SqlQueryRaw<ColumnSchema>(sql).ToListAsync();

            int idx = 1;
            foreach (var c in cols)
            {
                _ctx.ACLN.Add(new ACLN
                {
                    ID = $"{tableName} {c.COLUMN_NAME}",
                    tablename = tableName,
                    columnname = c.COLUMN_NAME,
                    chname = string.IsNullOrEmpty(c.COLUMN_COMMENT) ? c.COLUMN_NAME : c.COLUMN_COMMENT,
                    displayindex = idx,
                    isvisable = true,
                    isfix = false,
                    isreadonly = c.COLUMN_NAME.Equals("RoleCode", StringComparison.OrdinalIgnoreCase),
                    colwidth = c.DATA_TYPE.Contains("text") || c.DATA_TYPE.Contains("varchar") ? 200 : 120,
                    RuleDisplay = false, ResultDisplay = false,
                    IsNeed = false, IsNotNull = false,
                    IsKey = false, IsHead = false, IsSum = false, IsChange = false,
                });
                idx++;
            }
            if (cols.Count > 0) await _ctx.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // 首次导入失败时记录日志，不阻塞页面
            Console.WriteLine($"[ACLN] 自动补列失败 {tableName}: {ex.Message}");
        }
    }

    // 用于接收 INFORMATION_SCHEMA 查询结果的简单类型（必须有无参构造函数 + 匹配属性名）
    private class ColumnSchema
    {
        public string COLUMN_NAME { get; set; } = "";
        public string DATA_TYPE { get; set; } = "";
        public string? COLUMN_COMMENT { get; set; }
    }
}
