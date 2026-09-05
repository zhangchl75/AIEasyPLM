using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace AieasyPlm.Infrastructure.Auth;

public class JwtHelper
{
    private readonly IConfiguration _configuration;

    public JwtHelper(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>生成 Access Token（2 小时）</summary>
    public string GenerateToken(string account, string userGroup)
    {
        return GenerateJwt(account, userGroup, "access",
            int.TryParse(_configuration["Jwt:ExpireHours"], out var h) ? h : 2);
    }

    /// <summary>生成 Refresh Token（30 天）</summary>
    public string GenerateRefreshToken(string account, string userGroup)
    {
        return GenerateJwt(account, userGroup, "refresh", 720); // 30 days
    }

    /// <summary>验证 Token 并返回 ClaimsPrincipal</summary>
    public ClaimsPrincipal? ValidateToken(string token)
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_configuration["Jwt:Key"] ?? "AieasyPlmDefaultJwtKey2024!@#$%^&*()"));

        var handler = new JwtSecurityTokenHandler();
        try
        {
            var principal = handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = _configuration["Jwt:Issuer"] ?? "AieasyPlm",
                ValidAudience = _configuration["Jwt:Audience"] ?? "AieasyPlm",
                IssuerSigningKey = key,
                ClockSkew = TimeSpan.Zero
            }, out _);
            return principal;
        }
        catch
        {
            return null;
        }
    }

    private string GenerateJwt(string account, string userGroup, string tokenType, int expireHours)
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_configuration["Jwt:Key"] ?? "AieasyPlmDefaultJwtKey2024!@#$%^&*()"));

        var claims = new[]
        {
            new Claim(ClaimTypes.Name, account),
            new Claim("Account", account),
            new Claim("UserGroup", userGroup),
            new Claim("tokenType", tokenType),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"] ?? "AieasyPlm",
            audience: _configuration["Jwt:Audience"] ?? "AieasyPlm",
            claims: claims,
            expires: DateTime.UtcNow.AddHours(expireHours),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
