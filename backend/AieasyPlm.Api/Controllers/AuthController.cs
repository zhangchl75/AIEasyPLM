using System.Security.Claims;
using AieasyPlm.Repository.Interfaces;
using AieasyPlm.Service.Dtos;
using AieasyPlm.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AieasyPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IAUSRRepository _ausrRepo;

    public AuthController(IAuthService authService, IAUSRRepository ausrRepo)
    {
        _authService = authService;
        _ausrRepo = ausrRepo;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ApiResponse<LoginResultDto>> Login([FromBody] LoginDto dto)
    {
        var result = await _authService.LoginAsync(dto);
        if (result == null)
            return ApiResponse<LoginResultDto>.Fail("Invalid account or password", 401);
        return ApiResponse<LoginResultDto>.Ok(result);
    }

    /// <summary>刷新 Token（使用 refresh token 获取新的 access token）</summary>
    [HttpPost("refresh-token")]
    [AllowAnonymous]
    public ApiResponse<LoginResultDto> RefreshToken([FromBody] RefreshTokenDto dto)
    {
        var jwtHelper = HttpContext.RequestServices.GetRequiredService<AieasyPlm.Infrastructure.Auth.JwtHelper>();
        var principal = jwtHelper.ValidateToken(dto.RefreshToken);
        if (principal == null)
            return ApiResponse<LoginResultDto>.Fail("Invalid or expired refresh token", 401);

        var tokenType = principal.FindFirst("tokenType")?.Value;
        if (tokenType != "refresh")
            return ApiResponse<LoginResultDto>.Fail("Not a refresh token", 401);

        var account = principal.FindFirst("Account")?.Value ?? "";
        var userGroup = principal.FindFirst("UserGroup")?.Value ?? "";

        var newToken = jwtHelper.GenerateToken(account, userGroup);
        var newRefreshToken = jwtHelper.GenerateRefreshToken(account, userGroup);

        return ApiResponse<LoginResultDto>.Ok(new LoginResultDto
        {
            Token = newToken,
            RefreshToken = newRefreshToken,
            Account = account,
            UserGroup = userGroup
        });
    }

    [Authorize]
    [HttpPost("change-pwd")]
    public async Task<ApiResponse<object>> ChangePwd([FromBody] ChangePwdDto dto)
    {
        var account = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrEmpty(account)) return ApiResponse<object>.Fail("Unauthorized", 401);

        var user = await _ausrRepo.GetByAccountAsync(account);
        if (user == null || user.Pwd != dto.OldPwd) return ApiResponse<object>.Fail("原密码错误", 400);

        user.Pwd = dto.NewPwd;
        await _ausrRepo.UpdateAsync(user);
        await _ausrRepo.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { changed = true });
    }

    [Authorize]
    [HttpPost("save-sign")]
    public async Task<ApiResponse<object>> SaveSign([FromBody] SignDto dto)
    {
        var account = User.FindFirst(ClaimTypes.Name)?.Value;
        if (string.IsNullOrEmpty(account)) return ApiResponse<object>.Fail("Unauthorized", 401);

        var user = await _ausrRepo.GetByAccountAsync(account);
        if (user == null) return ApiResponse<object>.Fail("User not found", 404);

        if (!string.IsNullOrEmpty(dto.SignPic))
            user.SignPic = Convert.FromBase64String(dto.SignPic);
        if (!string.IsNullOrEmpty(dto.CADSignPic))
            user.CADSignPic = Convert.FromBase64String(dto.CADSignPic);

        await _ausrRepo.UpdateAsync(user);
        await _ausrRepo.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { saved = true });
    }
}

public class ChangePwdDto { public string OldPwd { get; set; } = ""; public string NewPwd { get; set; } = ""; }
public class SignDto { public string? SignPic { get; set; } public string? CADSignPic { get; set; } }
public class RefreshTokenDto { public string RefreshToken { get; set; } = ""; }

