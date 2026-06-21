using System.IdentityModel.Tokens.Jwt;
using System.Text;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PDMATHController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDMATHController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> List(
        [FromQuery] string athClass,[FromQuery] int objectId,
        [FromQuery] string? objectVersion=null)
    {
        var q = _ctx.PDMATH
            .Where(x => x.AthClass == athClass && x.ObjectId == objectId)
            .AsQueryable();
        if (!string.IsNullOrEmpty(objectVersion))
            q = q.Where(x => x.ObjectClass == objectVersion);
        var items = await q.OrderByDescending(x => x.Id)
            .Select(x => new {
                x.Id, x.AthClass, x.AthDesc, x.ObjectId, x.ObjectClass,
                x.FileName, x.Creator, x.CreateDate, x.Remark,
                hasFile = x.FileContent != null && x.FileContent.Length > 0
            })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { items });
    }

    [HttpPost("upload")]
    public async Task<ApiResponse<PDMATH>> Upload(
        [FromQuery] string athClass,[FromQuery] int objectId,
        [FromQuery] string? objectVersion,
        IFormFile file,
        [FromForm] string? athDesc,
        [FromForm] string? fileName)
    {
        if (file == null || file.Length == 0)
            return ApiResponse<PDMATH>.Fail("请选择文件");
        var userName = User.FindFirst("Account")?.Value ?? "";
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        var entity = new PDMATH
        {
            AthClass = athClass,
            ObjectId = objectId,
            ObjectClass = objectVersion ?? "",
            FileName = !string.IsNullOrWhiteSpace(fileName) ? fileName : file.FileName,
            FileContent = ms.ToArray(),
            AthDesc = !string.IsNullOrWhiteSpace(athDesc) ? athDesc : file.FileName,
            Creator = userName,
            CreateDate = DateTime.Now.ToString("yyyy-MM-dd")
        };
        _ctx.PDMATH.Add(entity);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDMATH>.Ok(entity);
    }

    [AllowAnonymous][HttpGet("{id}/download")]
    public async Task<IActionResult> Download(int id, [FromQuery] string? token, IConfiguration config)
    {
        if (string.IsNullOrEmpty(token)) return Unauthorized("缺少认证token");
        try
        {
            var key = Encoding.UTF8.GetBytes(config["Jwt:Key"] ?? "AieasyPlmDefaultJwtKey2024!@#$%^&*()");
            new JwtSecurityTokenHandler().ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = true
            }, out _);
        }
        catch { return Unauthorized("无效认证token"); }

        var e = await _ctx.PDMATH.FindAsync(id);
        if (e?.FileContent == null) return NotFound();
        return File(e.FileContent, "application/octet-stream", e.FileName ?? "download");
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var e = await _ctx.PDMATH.FindAsync(id);
        if (e == null) return ApiResponse<bool>.Fail("Not found", 404);
        _ctx.PDMATH.Remove(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }
}
