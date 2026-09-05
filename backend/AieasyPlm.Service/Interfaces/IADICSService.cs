using AieasyPlm.Service.Dtos;

namespace AieasyPlm.Service.Interfaces;

public interface IADICSService
{
    Task<PagedResult<AdicsDto>> GetPagedAsync(int page, int pageSize, string? dicClass = null, string? keyword = null);
    Task<List<AdicsDto>> GetByDicClassAsync(string dicClass);
    Task<AdicsDto?> GetByIdAsync(int id);
    Task<AdicsDto> CreateAsync(AdicsDto dto);
    Task<AdicsDto?> UpdateAsync(int id, AdicsDto dto);
    Task<bool> DeleteAsync(int id);
    Task<List<string>> GetDicClassesAsync();
    Task<TableConfigDto> GetTableConfigAsync();
}
