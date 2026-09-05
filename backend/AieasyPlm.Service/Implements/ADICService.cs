using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository.Interfaces;
using AieasyPlm.Service.Dtos;
using AieasyPlm.Service.Interfaces;
using AutoMapper;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Service.Implements;

public class ADICService : IADICService
{
    private readonly IADICRepository _repo;
    private readonly IACLNRepository _aclnRepo;
    private readonly IMapper _mapper;

    public ADICService(IADICRepository repo, IACLNRepository aclnRepo, IMapper mapper)
    {
        _repo = repo;
        _aclnRepo = aclnRepo;
        _mapper = mapper;
    }

    public async Task<PagedResult<AdicDto>> GetPagedAsync(int page, int pageSize, string? dicClass = null, string? keyword = null)
    {
        var (items, total) = await _repo.GetPagedOrderedAsync(page, pageSize,
            d => (string.IsNullOrEmpty(dicClass) || d.DicClass == dicClass)
              && (string.IsNullOrEmpty(keyword) || (d.DicName != null && d.DicName.Contains(keyword))
                || d.DicCode.Contains(keyword) || (d.DicClassName != null && d.DicClassName.Contains(keyword))));

        return new PagedResult<AdicDto>
        {
            Items = _mapper.Map<List<AdicDto>>(items),
            Total = total, Page = page, PageSize = pageSize
        };
    }

    public async Task<List<AdicDto>> GetByDicClassAsync(string dicClass)
    {
        var items = await _repo.GetByDicClassAsync(dicClass);
        return _mapper.Map<List<AdicDto>>(items);
    }

    public async Task<AdicDto?> GetByIdAsync(string dicCode)
    {
        var entity = await _repo.GetByIdAsync(dicCode);
        return entity == null ? null : _mapper.Map<AdicDto>(entity);
    }

    public async Task<AdicDto> CreateAsync(AdicDto dto)
    {
        // 行号自动填入：同分类下最大行号 + 1
        if (string.IsNullOrEmpty(dto.LinesNo) && !string.IsNullOrEmpty(dto.DicClass))
        {
            var maxLine = await _repo.GetMaxLinesNoAsync(dto.DicClass);
            dto.LinesNo = (maxLine + 1).ToString();
        }
        var entity = _mapper.Map<ADIC>(dto);
        await _repo.AddAsync(entity);
        await _repo.SaveChangesAsync();
        return _mapper.Map<AdicDto>(entity);
    }

    public async Task<AdicDto?> UpdateAsync(string dicCode, AdicDto dto)
    {
        var entity = await _repo.GetByIdAsync(dicCode);
        if (entity == null) return null;
        _mapper.Map(dto, entity);
        await _repo.UpdateAsync(entity);
        await _repo.SaveChangesAsync();
        return _mapper.Map<AdicDto>(entity);
    }

    public async Task<bool> DeleteAsync(string dicCode)
    {
        await _repo.DeleteByIdAsync(dicCode);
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
        var columns = await _aclnRepo.GetByTableNameAsync("ADIC");
        return new TableConfigDto
        {
            TableName = "ADIC",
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
