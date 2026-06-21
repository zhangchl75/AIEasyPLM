using AieasyPlm.Service.Dtos;
using AieasyPlm.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AieasyPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ADICController : ControllerBase
{
    private readonly IADICService _service;

    public ADICController(IADICService service) => _service = service;

    [HttpGet]
    public async Task<ApiResponse<PagedResult<AdicDto>>> GetPaged(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? dicClass = null, [FromQuery] string? keyword = null)
    {
        var r = await _service.GetPagedAsync(page, pageSize, dicClass, keyword);
        return ApiResponse<PagedResult<AdicDto>>.Ok(r);
    }

    [HttpGet("table-config")]
    [AllowAnonymous]
    public async Task<ApiResponse<TableConfigDto>> GetTableConfig()
        => ApiResponse<TableConfigDto>.Ok(await _service.GetTableConfigAsync());

    [HttpGet("classes")]
    public async Task<ApiResponse<List<string>>> GetClasses()
        => ApiResponse<List<string>>.Ok(await _service.GetDicClassesAsync());

    [HttpGet("{dicCode}")]
    public async Task<ApiResponse<AdicDto>> GetById(string dicCode)
    {
        var d = await _service.GetByIdAsync(dicCode);
        return d == null ? ApiResponse<AdicDto>.Fail("Not found", 404) : ApiResponse<AdicDto>.Ok(d);
    }

    [HttpPost]
    public async Task<ApiResponse<AdicDto>> Create([FromBody] AdicDto dto)
        => ApiResponse<AdicDto>.Ok(await _service.CreateAsync(dto));

    [HttpPut("{dicCode}")]
    public async Task<ApiResponse<AdicDto>> Update(string dicCode, [FromBody] AdicDto dto)
    {
        var r = await _service.UpdateAsync(dicCode, dto);
        return r == null ? ApiResponse<AdicDto>.Fail("Not found", 404) : ApiResponse<AdicDto>.Ok(r);
    }

    [HttpDelete("{dicCode}")]
    public async Task<ApiResponse<bool>> Delete(string dicCode)
    {
        await _service.DeleteAsync(dicCode);
        return ApiResponse<bool>.Ok(true);
    }
}
