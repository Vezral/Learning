using Api.Common;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure;

/// <summary>What endpoints use of <see cref="AppDbContext"/>, so they can be tested with a mock.</summary>
public interface IAppDbContext
{
    DbSet<TEntity> Set<TEntity>() where TEntity : class, IEntity;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
