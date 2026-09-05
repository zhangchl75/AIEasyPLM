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
    Task<(List<ADIC> Items, int Total)> GetPagedOrderedAsync(int page, int pageSize, System.Linq.Expressions.Expression<Func<ADIC, bool>>? predicate = null);
    Task<int> GetMaxLinesNoAsync(string dicClass);
}

public interface IADICSRepository : IBaseRepository<ADICS>
{
    Task<List<ADICS>> GetByDicClassAsync(string dicClass);
    Task<(List<ADICS> Items, int Total)> GetPagedOrderedAsync(int page, int pageSize, System.Linq.Expressions.Expression<Func<ADICS, bool>>? predicate = null);
}
