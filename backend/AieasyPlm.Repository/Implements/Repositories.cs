using System.Linq.Expressions;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Repository.Implements;

public class AUSRRepository : BaseRepository<AUSR>, IAUSRRepository
{
    public AUSRRepository(PlmDbContext context) : base(context) { }

    public async Task<AUSR?> GetByAccountAsync(string account)
        => await _dbSet.AsNoTracking().FirstOrDefaultAsync(a => a.Account == account);

    public async Task<bool> ValidateLoginAsync(string account, string password)
    {
        var user = await _dbSet.FirstOrDefaultAsync(a => a.Account == account && a.Pwd == password);
        return user != null;
    }
}

public class ACLNRepository : BaseRepository<ACLN>, IACLNRepository
{
    public ACLNRepository(PlmDbContext context) : base(context) { }

    public async Task<List<ACLN>> GetByTableNameAsync(string tableName)
        => await _dbSet.AsNoTracking()
            .Where(c => c.tablename == tableName && c.isvisable)
            .OrderBy(c => c.displayindex)
            .ToListAsync();
}

public class ADICRepository : BaseRepository<ADIC>, IADICRepository
{
    public ADICRepository(PlmDbContext context) : base(context) { }

    public async Task<List<ADIC>> GetByDicClassAsync(string dicClass)
        => await _dbSet.AsNoTracking()
            .Where(d => d.DicClass == dicClass)
            .OrderBy(d => d.LinesNo)
            .ToListAsync();

    public async Task<(List<ADIC> Items, int Total)> GetPagedOrderedAsync(int page, int pageSize, Expression<Func<ADIC, bool>>? predicate = null)
    {
        var query = _dbSet.AsNoTracking();
        if (predicate != null) query = query.Where(predicate);
        var total = await query.CountAsync();
        var items = await query
            .OrderBy(d => d.LinesNo)
            .ThenBy(d => d.DicCode)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();
        return (items, total);
    }

    public async Task<int> GetMaxLinesNoAsync(string dicClass)
    {
        var lines = await _dbSet.AsNoTracking()
            .Where(d => d.DicClass == dicClass && d.LinesNo != null)
            .Select(d => d.LinesNo)
            .ToListAsync();
        int max = 0;
        foreach (var l in lines)
        {
            if (int.TryParse(l, out var n) && n > max) max = n;
        }
        return max;
    }
}

public class ADICSRepository : BaseRepository<ADICS>, IADICSRepository
{
    public ADICSRepository(PlmDbContext context) : base(context) { }

    public async Task<List<ADICS>> GetByDicClassAsync(string dicClass)
        => await _dbSet.AsNoTracking()
            .Where(d => d.DicClass == dicClass)
            .OrderBy(d => d.Id)
            .ToListAsync();

    public async Task<(List<ADICS> Items, int Total)> GetPagedOrderedAsync(int page, int pageSize, Expression<Func<ADICS, bool>>? predicate = null)
    {
        var query = _dbSet.AsNoTracking();
        if (predicate != null) query = query.Where(predicate);
        var total = await query.CountAsync();
        var items = await query
            .OrderBy(d => d.DicClass)
            .ThenBy(d => d.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();
        return (items, total);
    }
}
