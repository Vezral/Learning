using Api.Features.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure;

/// <summary>Data access only: the schema comes from Migrations/Schema, not EF migrations; keep in sync.</summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    // Every IEntityTypeConfiguration<T> in this assembly, e.g. Features/Tasks/TaskItemConfiguration.cs.
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
