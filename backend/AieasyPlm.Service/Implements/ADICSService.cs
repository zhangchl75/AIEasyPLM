using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository.Interfaces;
using AieasyPlm.Service.Dtos;
using AieasyPlm.Service.Interfaces;
using AutoMapper;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Service.Implements;

public class ADICSService : IADICSService
{
    private readonly IADICSRepository _repo;
    private readonly IACLNRepository _aclnRepo;
    private readonly IMapper _mapper;

    public ADICSService(IADICSRepository repo, IACLNRepository aclnRepo, IMapper mapper)
    {
        _repo = repo;
        _aclnRepo = aclnRepo;
        _mapper = mapper;
    }

    public async Task<PagedResult<AdicsDto>> GetPagedAsync(int page, int pageSize, string? dicClass = null, string? keyword = null)
    {
        var (items, total) = await _repo.GetPagedOrderedAsync(page, pageSize,
            d => (string.IsNullOrEmpty(dicClass) || d.DicClass == dicClass)
              && (string.IsNullOrEmpty(keyword) || d.DicName.Contains(keyword)
                || d.DicClass.Contains(keyword) || (d.Remark != null && d.Remark.Contains(keyword))));

        return new PagedResult<AdicsDto>
        {
            Items = _mapper.Map<List<AdicsDto>>(items),
            Total = total, Page = page, PageSize = pageSize
        };
    }

    public async Task<List<AdicsDto>> GetByDicClassAsync(string dicClass)
    {
        var items = await _repo.GetByDicClassAsync(dicClass);
        return _mapper.Map<List<AdicsDto>>(items);
    }

    public async Task<AdicsDto?> GetByIdAsync(int id)
    {
        var entity = await _repo.GetByIdAsync(id);
        return entity == null ? null : _mapper.Map<AdicsDto>(entity);
    }

    public async Task<AdicsDto> CreateAsync(AdicsDto dto)
    {
        var entity = _mapper.Map<ADICS>(dto);
        await _repo.AddAsync(entity);
        await _repo.SaveChangesAsync();
        return _mapper.Map<AdicsDto>(entity);
    }

    public async Task<AdicsDto?> UpdateAsync(int id, AdicsDto dto)
    {
        var entity = await _repo.GetByIdAsync(id);
        if (entity == null) return null;
        _mapper.Map(dto, entity);
        await _repo.UpdateAsync(entity);
        await _repo.SaveChangesAsync();
        return _mapper.Map<AdicsDto>(entity);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        await _repo.DeleteByIdAsync(id);
        await _repo.SaveChangesAsync();
        return true;
    }

    public async Task<List<string>> GetDicClassesAsync()
    {
        var all = await _repo.GetAllAsync();
        return all.Where(d => !string.IsNullOrEmpty(d.DicClass))
                  .Select(d => d.DicClass!)
                  .Distinct()
                  .OrderBy(c => c)
                  .ToList();
    }

    public async Task<TableConfigDto> GetTableConfigAsync()
    {
        var columns = await _aclnRepo.GetByTableNameAsync("ADICS");
        return new TableConfigDto
        {
            TableName = "ADICS",
            Columns = columns.Select(c => new ColumnConfigDto
            {
                ColumnName = c.columnname ?? "",
                ChName = c.chname ?? c.columnname ?? "",
                EnName = c.enname,
                DisplayIndex = c.displayindex ?? 0,
                IsVisable = c.isvisable,
                IsReadonly = c.isreadonly,
                IsNotNull = c.IsNotNull ?? false,
                ColWidth = c.colwidth > 0 ? c.colwidth : 120,
                IsFix = c.isfix,
                IsNeed = c.IsNeed,
                DefaultValue = c.DefaultValue,
                IsKey = c.IsKey,
                RuleDisplay = c.RuleDisplay,
                RuleNo = c.RuleNo
            }).ToList()
        };
    }
}
