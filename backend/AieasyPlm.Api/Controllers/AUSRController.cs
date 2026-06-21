using System.Security.Claims;
using AieasyPlm.Service.Dtos;
using AieasyPlm.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AieasyPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AUSRController : ControllerBase
{
    private readonly IAUSRService _ausrService;

    public AUSRController(IAUSRService ausrService)
    {
        _ausrService = ausrService;
    }

    /// <summary>
    /// Get paginated user list
    /// </summary>
    [HttpGet]
    public async Task<ApiResponse<PagedResult<AusrDto>>> GetPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null)
    {
        var result = await _ausrService.GetPagedAsync(page, pageSize, keyword);
        return ApiResponse<PagedResult<AusrDto>>.Ok(result);
    }

    /// <summary>
    /// Get user by account
    /// </summary>
    [HttpGet("{account}")]
    public async Task<ApiResponse<AusrDto>> GetById(string account)
    {
        var user = await _ausrService.GetByIdAsync(account);
        if (user == null)
            return ApiResponse<AusrDto>.Fail("User not found", 404);
        return ApiResponse<AusrDto>.Ok(user);
    }

    /// <summary>
    /// Create a new user
    /// </summary>
    [HttpPost]
    public async Task<ApiResponse<AusrDto>> Create([FromBody] CreateUpdateAusrDto dto)
    {
        var creator = User.FindFirst(ClaimTypes.Name)?.Value ?? "system";
        var result = await _ausrService.CreateAsync(dto, creator);
        return ApiResponse<AusrDto>.Ok(result);
    }

    /// <summary>
    /// Update user
    /// </summary>
    [HttpPut("{account}")]
    public async Task<ApiResponse<AusrDto>> Update(string account, [FromBody] CreateUpdateAusrDto dto)
    {
        var result = await _ausrService.UpdateAsync(account, dto);
        if (result == null)
            return ApiResponse<AusrDto>.Fail("User not found", 404);
        return ApiResponse<AusrDto>.Ok(result);
    }

    /// <summary>
    /// Delete user
    /// </summary>
    [HttpDelete("{account}")]
    public async Task<ApiResponse<bool>> Delete(string account)
    {
        await _ausrService.DeleteAsync(account);
        return ApiResponse<bool>.Ok(true);
    }

    /// <summary>
    /// Get table column configuration (driven by ACLN table)
    /// </summary>
    [HttpGet("table-config")]
    [AllowAnonymous]
    public async Task<ApiResponse<TableConfigDto>> GetTableConfig()
    {
        var config = await _ausrService.GetTableConfigAsync();
        return ApiResponse<TableConfigDto>.Ok(config);
    }
}
