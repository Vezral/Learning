using Api.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Api.Infrastructure;

/// <summary>Sets <see cref="IAuditable.UpdatedDate"/> on modified entities (added ones get a generated one).</summary>
public class UpdatedDateInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        SetUpdatedDate(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken)
    {
        SetUpdatedDate(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private static void SetUpdatedDate(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var entry in context.ChangeTracker.Entries<IAuditable>().Where(e => e.State == EntityState.Modified))
        {
            entry.Property(nameof(IAuditable.UpdatedDate)).CurrentValue = now;
        }
    }
}
