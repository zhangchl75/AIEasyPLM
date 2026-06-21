using AieasyPlm.Service.Dtos;

namespace AieasyPlm.Service.Interfaces;

public interface IAuthService
{
    Task<LoginResultDto?> LoginAsync(LoginDto dto);
}
