using System.Security.Claims;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class AMSGController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public AMSGController(PlmDbContext ctx) => _ctx = ctx;

    private string CurrentUser => User.FindFirst(ClaimTypes.Name)?.Value ?? "system";

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? keyword = null)
    {
        var q = _ctx.AMSG.AsQueryable();

        // 只显示发送给当前用户或所有人的消息（MsgToRange为空=全体）
        q = q.Where(x =>
            string.IsNullOrEmpty(x.MsgToRange) ||
            x.MsgToRange == "ALL" ||
            x.MsgToRange == CurrentUser);

        if (!string.IsNullOrEmpty(keyword))
            q = q.Where(x => x.MsgTitle != null && x.MsgTitle.Contains(keyword));

        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.SendDate)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new { items, total, page, pageSize });
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<AMSG>> Get(int id)
    {
        var e = await _ctx.AMSG.FindAsync(id);
        if (e == null) return ApiResponse<AMSG>.Fail("消息不存在", 404);

        // 只能查看发送给自己或所有人的消息
        if (!string.IsNullOrEmpty(e.MsgToRange) && e.MsgToRange != "ALL" && e.MsgToRange != CurrentUser)
            return ApiResponse<AMSG>.Fail("无权查看该消息", 403);

        return ApiResponse<AMSG>.Ok(e);
    }

    [HttpPut("{id}/read")]
    public async Task<ApiResponse<AMSG>> MarkAsRead(int id)
    {
        var e = await _ctx.AMSG.FindAsync(id);
        if (e == null) return ApiResponse<AMSG>.Fail("消息不存在", 404);

        // 只能标记发送给自己或所有人的消息
        if (!string.IsNullOrEmpty(e.MsgToRange) && e.MsgToRange != "ALL" && e.MsgToRange != CurrentUser)
            return ApiResponse<AMSG>.Fail("无权操作该消息", 403);

        e.IsRead = true;
        e.ReadDate = DateTime.Now;
        await _ctx.SaveChangesAsync();
        return ApiResponse<AMSG>.Ok(e);
    }

    [HttpPost]
    public async Task<ApiResponse<AMSG>> Create([FromBody] AMSG dto)
    {
        dto.MsgFrom = CurrentUser;
        dto.SendDate = DateTime.Now;
        dto.IsSend = true;
        dto.IsRead = false;
        _ctx.AMSG.Add(dto);
        await _ctx.SaveChangesAsync();
        return ApiResponse<AMSG>.Ok(dto);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var e = await _ctx.AMSG.FindAsync(id);
        if (e == null) return ApiResponse<bool>.Fail("消息不存在", 404);

        _ctx.AMSG.Remove(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }
}
