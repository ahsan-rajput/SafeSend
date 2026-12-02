using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SafeSend.Data;

namespace SafeSend.Repositories;

// EF Core implementation of the generic repository. Entity-specific repositories inherit from it.
public class Repository<T>(ApplicationDbContext context) : IRepository<T> where T : class
{
    protected readonly ApplicationDbContext Context = context;
    protected DbSet<T> Set => Context.Set<T>();

    public virtual async Task<T?> GetByIdAsync(int id) => await Set.FindAsync(id);

    public virtual async Task<IReadOnlyList<T>> GetAllAsync() => await Set.AsNoTracking().ToListAsync();

    public virtual async Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate) =>
        await Set.Where(predicate).ToListAsync();

    public virtual Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate) =>
        Set.FirstOrDefaultAsync(predicate);

    public virtual Task<int> CountAsync(Expression<Func<T, bool>> predicate) => Set.CountAsync(predicate);

    public virtual async Task AddAsync(T entity) => await Set.AddAsync(entity);

    public virtual void Update(T entity) => Set.Update(entity);

    public virtual void Remove(T entity) => Set.Remove(entity);

    public virtual void RemoveRange(IEnumerable<T> entities) => Set.RemoveRange(entities);

    public virtual Task<int> SaveChangesAsync() => Context.SaveChangesAsync();
}
