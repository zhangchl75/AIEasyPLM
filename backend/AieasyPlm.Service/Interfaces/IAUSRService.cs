using AieasyPlm.Service.Dtos;

namespace AieasyPlm.Service.Interfaces;

public interface IAUSRService
{
    Task<PagedResult<AusrDto>> GetPagedAsync(int page, int pageSize, string? keyword = null);
    Task<AusrDto?> GetByIdAsync(string account);
    Task<AusrDto> CreateAsync(CreateUpdateAusrDto dto, string creator);
    Task<AusrDto?> UpdateAsync(string account, CreateUpdateAusrDto dto);
    Task<bool> DeleteAsync(string account);
    Task<TableConfigDto> GetTableConfigAsync();
}
