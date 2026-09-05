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
public class AUTHPermController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public AUTHPermController(PlmDbContext ctx) => _ctx = ctx;

    private string CurrentUser => User.FindFirst(ClaimTypes.Name)?.Value ?? "system";

    // 获取全部权限定义（构建权限矩阵的行）
    [HttpGet]
    public async Task<ApiResponse<List<AUTH>>> GetAll()
    {
        var list = await _ctx.AUTH.Where(a => a.State == true)
            .OrderBy(a => a.MenuName).ThenBy(a => a.AuthType)
            .ToListAsync();
        return ApiResponse<List<AUTH>>.Ok(list);
    }

    // 查询用户/角色的已有权限值
    [HttpGet("values")]
    public async Task<ApiResponse<List<AUTHVAL>>> GetValues(
        [FromQuery] string account, [FromQuery] bool? isUser)
    {
        var q = _ctx.AUTHVAL.Where(v => v.Account == account);
        if (isUser.HasValue) q = q.Where(v => v.IsUser == isUser.Value);
        return ApiResponse<List<AUTHVAL>>.Ok(await q.ToListAsync());
    }

    // 批量保存权限变更（增量：add + remove）
    [HttpPost("batch")]
    public async Task<ApiResponse<bool>> BatchSave([FromBody] AuthBatchDto dto)
    {
        if (string.IsNullOrEmpty(dto.Account))
            return ApiResponse<bool>.Fail("账号不能为空");

        var now = DateTime.Now;

        // 删除取消的权限（菜单权限：AuthObj=null；文件夹权限：AuthObj 匹配）
        if (dto.Remove?.Count > 0)
        {
            foreach (var item in dto.Remove)
            {
                var q = _ctx.AUTHVAL.Where(v => v.Account == dto.Account && v.IsUser == dto.IsUser && v.AuthCode == item.Code);
                if (item.Obj != null)
                    q = q.Where(v => v.AuthObj == item.Obj && v.AuthObjClass == item.ObjClass);
                else
                    q = q.Where(v => v.AuthObj == null);
                var toRemove = await q.ToListAsync();
                _ctx.AUTHVAL.RemoveRange(toRemove);
            }
        }

        // 新增勾选的权限
        if (dto.Add?.Count > 0)
        {
            foreach (var item in dto.Add)
            {
                var existing = await _ctx.AUTHVAL.FirstOrDefaultAsync(v =>
                    v.Account == dto.Account && v.IsUser == dto.IsUser && v.AuthCode == item.Code
                    && ((item.Obj == null && v.AuthObj == null) || (v.AuthObj == item.Obj && v.AuthObjClass == item.ObjClass)));
                if (existing != null)
                {
                    // 已存在则更新时间范围
                    existing.StartTime = item.Start;
                    existing.EndTime = item.End;
                }
                else
                {
                    _ctx.AUTHVAL.Add(new AUTHVAL
                    {
                        AuthCode = item.Code, Account = dto.Account,
                        IsUser = dto.IsUser, Creator = CurrentUser, CreateDate = now,
                        AuthObj = item.Obj, AuthObjClass = item.ObjClass,
                        StartTime = item.Start, EndTime = item.End,
                    });
                }
            }
        }

        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    public class AuthBatchDto
    {
        public string Account { get; set; } = "";
        public bool? IsUser { get; set; }
        public List<AuthGrantItem>? Add { get; set; }
        public List<AuthGrantItem>? Remove { get; set; }
    }

    public class AuthGrantItem
    {
        public string Code { get; set; } = "";
        public string? Obj { get; set; }
        public string? ObjClass { get; set; }
        public DateTime? Start { get; set; }
        public DateTime? End { get; set; }
    }
}
