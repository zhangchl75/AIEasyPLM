using AieasyPlm.Domain.Entities;

namespace AieasyPlm.Repository.Interfaces;

public interface IAUSRRepository : IBaseRepository<AUSR>
{
    Task<AUSR?> GetByAccountAsync(string account);
    Task<bool> ValidateLoginAsync(string account, string password);
}

public interface IACLNRepository : IBaseRepository<ACLN>
{
    Task<List<ACLN>> GetByTableNameAsync(string tableName);
}

public interface IADICRepository : IBaseRepository<ADIC>
{
    Task<List<ADIC>> GetByDicClassAsync(string dicClass);
}
