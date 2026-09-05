using AieasyPlm.Service.Dtos;
using AieasyPlm.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AieasyPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ADICSController : ControllerBase
{
    private readonly IADICSService _service;

    public ADICSController(IADICSService service) => _service = service;

    [HttpGet]
    public async Task<ApiResponse<PagedResult<AdicsDto>>> GetPaged(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? dicClass = null, [FromQuery] string? keyword = null)
    {
        var r = await _service.GetPagedAsync(page, pageSize, dicClass, keyword);
        return ApiResponse<PagedResult<AdicsDto>>.Ok(r);
    }

    [HttpGet("table-config")]
    [AllowAnonymous]
    public async Task<ApiResponse<TableConfigDto>> GetTableConfig()
        => ApiResponse<TableConfigDto>.Ok(await _service.GetTableConfigAsync());

    [HttpGet("classes")]
    public async Task<ApiResponse<List<string>>> GetClasses()
        => ApiResponse<List<string>>.Ok(await _service.GetDicClassesAsync());

    [HttpGet("{id:int}")]
    public async Task<ApiResponse<AdicsDto>> GetById(int id)
    {
        var d = await _service.GetByIdAsync(id);
        return d == null ? ApiResponse<AdicsDto>.Fail("Not found", 404) : ApiResponse<AdicsDto>.Ok(d);
    }

    [HttpPost]
    public async Task<ApiResponse<AdicsDto>> Create([FromBody] AdicsDto dto)
        => ApiResponse<AdicsDto>.Ok(await _service.CreateAsync(dto));

    [HttpPut("{id:int}")]
    public async Task<ApiResponse<AdicsDto>> Update(int id, [FromBody] AdicsDto dto)
    {
        var r = await _service.UpdateAsync(id, dto);
        return r == null ? ApiResponse<AdicsDto>.Fail("Not found", 404) : ApiResponse<AdicsDto>.Ok(r);
    }

    [HttpDelete("{id:int}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        await _service.DeleteAsync(id);
        return ApiResponse<bool>.Ok(true);
    }
}
