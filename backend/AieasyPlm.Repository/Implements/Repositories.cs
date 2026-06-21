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
}
