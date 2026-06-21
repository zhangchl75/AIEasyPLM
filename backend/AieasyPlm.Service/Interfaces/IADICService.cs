using AieasyPlm.Service.Dtos;

namespace AieasyPlm.Service.Interfaces;

public interface IADICService
{
    Task<PagedResult<AdicDto>> GetPagedAsync(int page, int pageSize, string? dicClass = null, string? keyword = null);
    Task<List<AdicDto>> GetByDicClassAsync(string dicClass);
    Task<AdicDto?> GetByIdAsync(string dicCode);
    Task<AdicDto> CreateAsync(AdicDto dto);
    Task<AdicDto?> UpdateAsync(string dicCode, AdicDto dto);
    Task<bool> DeleteAsync(string dicCode);
    Task<List<string>> GetDicClassesAsync();
    Task<TableConfigDto> GetTableConfigAsync();
}
