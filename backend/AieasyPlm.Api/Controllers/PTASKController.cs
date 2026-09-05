using System.Text.Json;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PTASKController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PTASKController(PlmDbContext ctx) => _ctx = ctx;

    // 获取任务列表（支持 user 模式和管理员 taskClass 模式）
    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page=1, [FromQuery] int pageSize=50,
        [FromQuery] string? keyword=null, [FromQuery] string? state=null,
        [FromQuery] string? taskClass=null,
        [FromQuery] bool? isComplete=null)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        var q = _ctx.PTASK.AsQueryable();

        // taskClass 模式：管理员查看指定分类的全部任务，不过滤用户
        if (!string.IsNullOrEmpty(taskClass))
        {
            q = q.Where(x => x.TaskClass == taskClass);
            if (isComplete.HasValue)
                q = q.Where(x => (x.IsComplete ?? false) == isComplete.Value);
        }
        else
        {
            // 过滤当前用户相关的任务（Receiver/Sender/Creator/ToReporter）
            q = q.Where(x =>
                x.Receiver == userName || x.Sender == userName ||
                x.Creator == userName || x.ToReporter == userName);

            if (isComplete.HasValue)
                q = q.Where(x => (x.IsComplete ?? false) == isComplete.Value);
            else
                q = q.Where(x => !(x.IsComplete ?? false));
        }

        if (!string.IsNullOrEmpty(state))
            q = q.Where(x => x.State == state);

        if (!string.IsNullOrEmpty(keyword))
            q = q.Where(x =>
                (x.TaskName != null && x.TaskName.Contains(keyword)) ||
                (x.TaskCode != null && x.TaskCode.Contains(keyword)) ||
                (x.TaskDesc != null && x.TaskDesc.Contains(keyword)));

        var total = await q.CountAsync();
        var items = await q
            .OrderBy(x => x.TaskLevel)
            .ThenBy(x => x.CreateDate)
            .Skip((page-1)*pageSize).Take(pageSize)
            .ToListAsync();

        return ApiResponse<object>.Ok(new { items, total, page, pageSize });
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PTASK>> Get(int id)
    {
        var e = await _ctx.PTASK.FindAsync(id);
        return e == null ? ApiResponse<PTASK>.Fail("Not found", 404) : ApiResponse<PTASK>.Ok(e);
    }

    [HttpPost]
    public async Task<ApiResponse<PTASK>> Create([FromBody] PTASK e)
    {
        _ctx.PTASK.Add(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PTASK>.Ok(e);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<PTASK>> Update(int id, [FromBody] PTASK e)
    {
        var x = await _ctx.PTASK.FindAsync(id);
        if (x == null) return ApiResponse<PTASK>.Fail("Not found", 404);
        _ctx.Entry(x).CurrentValues.SetValues(e);
        x.Id = id;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PTASK>.Ok(x);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var x = await _ctx.PTASK.FindAsync(id);
        if (x == null) return ApiResponse<bool>.Fail("Not found", 404);
        _ctx.PTASK.Remove(x);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    // 接受任务
    [HttpPut("{id}/accept")]
    public async Task<ApiResponse<PTASK>> Accept(int id)
    {
        var x = await _ctx.PTASK.FindAsync(id);
        if (x == null) return ApiResponse<PTASK>.Fail("Not found", 404);
        var userName = User.FindFirst("Account")?.Value ?? "";
        x.Receiver = userName;
        x.ReceivedDate = DateTime.Now;
        x.State = "PDM_TASKSTATE2";
        await _ctx.SaveChangesAsync();
        return ApiResponse<PTASK>.Ok(x);
    }

    // 获取任务汇报列表
    [HttpGet("{taskId}/reports")]
    public async Task<ApiResponse<object>> GetReports(int taskId,
        [FromQuery] int page=1, [FromQuery] int pageSize=50)
    {
        var q = _ctx.PTASKRPT.Where(x => x.TaskId == taskId);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.CreateDate)
            .Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new { items, total, page, pageSize });
    }

    // 创建任务汇报
    [HttpPost("{taskId}/reports")]
    public async Task<ApiResponse<PTASKRPT>> CreateReport(int taskId, [FromBody] PTASKRPT e)
    {
        e.TaskId = taskId;
        var userName = User.FindFirst("Account")?.Value ?? "";
        e.Creator = userName;
        e.Reporter = userName;
        e.CreateDate = DateTime.Now;
        e.ReportDate = DateTime.Now;
        // 从任务取汇报接收人
        var task = await _ctx.PTASK.FindAsync(taskId);
        if (task != null)
        {
            e.ToReporter = task.ToReporter;
            task.LastReportDate = DateTime.Now;
            if (e.IsComplete == true)
            {
                task.State = "PDM_TASKSTATE5";
                task.IsComplete = true;
            }
        }
        _ctx.PTASKRPT.Add(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PTASKRPT>.Ok(e);
    }

    // 标记汇报已读
    [HttpPut("reports/{reportId}/read")]
    public async Task<ApiResponse<bool>> MarkReportRead(int reportId)
    {
        var rpt = await _ctx.PTASKRPT.FindAsync(reportId);
        if (rpt == null) return ApiResponse<bool>.Fail("Not found", 404);
        var userName = User.FindFirst("Account")?.Value ?? "";
        if (rpt.ToReporter != userName) return ApiResponse<bool>.Fail("只有汇报接收人才能标记已读");
        rpt.IsRead = true;
        rpt.ReadDate = DateTime.Now;
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    [AllowAnonymous][HttpGet("table-config")]
    public async Task<ApiResponse<TableConfigDto>> GetTableConfig()
    {
        var cols = await _ctx.ACLN.Where(a => a.tablename == "PTASK")
            .OrderBy(a => a.displayindex).ToListAsync();
        return ApiResponse<TableConfigDto>.Ok(new TableConfigDto
        {
            TableName = "PTASK",
            Columns = cols.Select(c => new ColumnConfigDto
            {
                ColumnName = ToCamel(c.columnname),
                ChName = c.chname ?? c.columnname ?? "",
                DisplayIndex = c.displayindex ?? 0,
                IsVisable = c.isvisable,
                IsReadonly = c.isreadonly,
                IsNotNull = c.IsNotNull ?? false,
                ColWidth = c.colwidth > 0 ? c.colwidth : 120,
                IsFix = c.isfix,
                RuleDisplay = c.RuleDisplay
            }).ToList()
        });
    }

    private static string ToCamel(string? s) =>
        string.IsNullOrEmpty(s) ? "" : JsonNamingPolicy.CamelCase.ConvertName(s);
}
