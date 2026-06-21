using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Repository.Interfaces;

public interface IBaseRepository<T> where T : class
{
    Task<T?> GetByIdAsync(object id);
    Task<List<T>> GetAllAsync();
    Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate);
    Task<(List<T> Items, int Total)> GetPagedAsync(int page, int pageSize, Expression<Func<T, bool>>? predicate = null);
    Task<T> AddAsync(T entity);
    Task UpdateAsync(T entity);
    Task DeleteAsync(T entity);
    Task DeleteByIdAsync(object id);
    Task<int> SaveChangesAsync();
}
