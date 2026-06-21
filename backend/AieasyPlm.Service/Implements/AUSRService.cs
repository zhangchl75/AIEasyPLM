using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository.Interfaces;
using AieasyPlm.Service.Dtos;
using AieasyPlm.Service.Interfaces;
using AutoMapper;

namespace AieasyPlm.Service.Implements;

public class AUSRService : IAUSRService
{
    private readonly IAUSRRepository _ausrRepo;
    private readonly IACLNRepository _aclnRepo;
    private readonly IMapper _mapper;

    public AUSRService(IAUSRRepository ausrRepo, IACLNRepository aclnRepo, IMapper mapper)
    {
        _ausrRepo = ausrRepo;
        _aclnRepo = aclnRepo;
        _mapper = mapper;
    }

    public async Task<PagedResult<AusrDto>> GetPagedAsync(int page, int pageSize, string? keyword = null)
    {
        var (items, total) = await _ausrRepo.GetPagedAsync(page, pageSize,
            string.IsNullOrWhiteSpace(keyword) ? null :
                a => (a.AccountName != null && a.AccountName.Contains(keyword))
                  || a.Account.Contains(keyword)
                  || (a.EmpNo != null && a.EmpNo.Contains(keyword)));

        return new PagedResult<AusrDto>
        {
            Items = _mapper.Map<List<AusrDto>>(items),
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<AusrDto?> GetByIdAsync(string account)
    {
        var entity = await _ausrRepo.GetByAccountAsync(account);
        return entity == null ? null : _mapper.Map<AusrDto>(entity);
    }

    public async Task<AusrDto> CreateAsync(CreateUpdateAusrDto dto, string creator)
    {
        var entity = _mapper.Map<AUSR>(dto);
        entity.CreateDate = DateTime.Now;
        entity.Creator = creator;
        if (string.IsNullOrEmpty(entity.Pwd)) entity.Pwd = " ";
        if (string.IsNullOrEmpty(entity.State)) entity.State = "1";
        if (!string.IsNullOrEmpty(dto.SignPicBase64)) entity.SignPic = Convert.FromBase64String(dto.SignPicBase64);
        await _ausrRepo.AddAsync(entity);
        await _ausrRepo.SaveChangesAsync();
        return _mapper.Map<AusrDto>(entity);
    }

    public async Task<AusrDto?> UpdateAsync(string account, CreateUpdateAusrDto dto)
    {
        var entity = await _ausrRepo.GetByAccountAsync(account);
        if (entity == null) return null;

        // Map only non-null properties from dto to entity
        entity.AccountName = dto.AccountName ?? entity.AccountName;
        entity.EmpNo = dto.EmpNo ?? entity.EmpNo;
        if (dto.Pwd != null) entity.Pwd = dto.Pwd;
        entity.UserGroup = dto.UserGroup ?? entity.UserGroup;
        entity.UserType = dto.UserType ?? entity.UserType;
        entity.IsSSO = dto.IsSSO ?? entity.IsSSO;
        if (dto.IsOnline.HasValue) entity.IsOnline = dto.IsOnline;
        entity.State = dto.State ?? entity.State;
        entity.PCname = dto.PCname ?? entity.PCname;
        entity.CardNo = dto.CardNo ?? entity.CardNo;
        entity.LeastPwd = dto.LeastPwd ?? entity.LeastPwd;
        entity.LongestPwd = dto.LongestPwd ?? entity.LongestPwd;
        entity.ExpiredDate = dto.ExpiredDate ?? entity.ExpiredDate;
        entity.FirstPwd = dto.FirstPwd ?? entity.FirstPwd;
        if (!string.IsNullOrEmpty(dto.SignPicBase64)) entity.SignPic = Convert.FromBase64String(dto.SignPicBase64);

        await _ausrRepo.UpdateAsync(entity);
        await _ausrRepo.SaveChangesAsync();
        return _mapper.Map<AusrDto>(entity);
    }

    public async Task<bool> DeleteAsync(string account)
    {
        await _ausrRepo.DeleteByIdAsync(account);
        await _ausrRepo.SaveChangesAsync();
        return true;
    }

    public async Task<TableConfigDto> GetTableConfigAsync()
    {
        var columns = await _aclnRepo.GetByTableNameAsync("AUSR");
        return new TableConfigDto
        {
            TableName = "AUSR",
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
