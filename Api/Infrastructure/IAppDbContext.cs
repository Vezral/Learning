using Api.Features.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure;

/// <summary>What endpoints use of <see cref="AppDbContext"/>, so they can be tested with a mock.</summary>
public interface IAppDbContext
{
    DbSet<TaskItem> Tasks { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
