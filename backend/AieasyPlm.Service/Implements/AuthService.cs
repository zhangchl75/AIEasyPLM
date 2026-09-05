using AieasyPlm.Infrastructure.Auth;
using AieasyPlm.Repository.Interfaces;
using AieasyPlm.Service.Dtos;
using AieasyPlm.Service.Interfaces;

namespace AieasyPlm.Service.Implements;

public class AuthService : IAuthService
{
    private readonly IAUSRRepository _ausrRepo;
    private readonly JwtHelper _jwtHelper;

    public AuthService(IAUSRRepository ausrRepo, JwtHelper jwtHelper)
    {
        _ausrRepo = ausrRepo;
        _jwtHelper = jwtHelper;
    }

    public async Task<LoginResultDto?> LoginAsync(LoginDto dto)
    {
        var user = await _ausrRepo.GetByAccountAsync(dto.Account);
        if (user == null) return null;

        // In real system, use proper password hashing
        if (user.Pwd != dto.Password) return null;

        var token = _jwtHelper.GenerateToken(user.Account, user.UserGroup ?? "UserNorm");
        var refreshToken = _jwtHelper.GenerateRefreshToken(user.Account, user.UserGroup ?? "UserNorm");

        return new LoginResultDto
        {
            Token = token,
            RefreshToken = refreshToken,
            Account = user.Account,
            AccountName = user.AccountName,
            UserGroup = user.UserGroup
        };
    }
}
