using Api.Common;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure;

/// <summary>Data access only: the schema comes from Migrations/Schema, not EF migrations; keep in sync.</summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    private static readonly Type[] _entityTypes = [.. typeof(AppDbContext).Assembly.GetTypes()
        .Where(type => type.IsClass && !type.IsAbstract && type.IsAssignableTo(typeof(IEntity)))];

    // Explicit: DbContext.Set<T>() lacks the IEntity constraint, so it can't implement the interface method directly.
    DbSet<TEntity> IAppDbContext.Set<TEntity>() => Set<TEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        foreach (var entityType in _entityTypes)
        {
            modelBuilder.Entity(entityType);
        }

        // Every IEntityTypeConfiguration<T> in this assembly, e.g. Features/Tasks/TaskItemConfiguration.cs.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
