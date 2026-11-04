using Api.Features.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Api.Infrastructure;

/// <summary>
/// What endpoints use of <see cref="AppDbContext"/>, so they can be tested with a mock. Registered by the Scrutor scan
/// in Program.cs (matching interface name).
/// </summary>
public interface IAppDbContext
{
    DbSet<TaskItem> Tasks { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
