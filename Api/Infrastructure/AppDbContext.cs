using Api.Features.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure;

/// <summary>
/// Data access only: the schema is created by the SQL scripts in Migrations/, not by EF Core migrations, so this
/// model must match them.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    // Every IEntityTypeConfiguration<T> in this assembly, e.g. Features/Tasks/TaskItemConfiguration.cs.
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
