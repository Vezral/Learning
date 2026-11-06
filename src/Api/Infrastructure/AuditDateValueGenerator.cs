using Api.Common;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace Api.Infrastructure;

/// <summary>Generates both <see cref="IAuditable"/> dates on add: one timestamp, so they're equal.</summary>
public class AuditDateValueGenerator : ValueGenerator<DateTimeOffset>
{
    public override bool GeneratesTemporaryValues => false;

    public override DateTimeOffset Next(EntityEntry entry)
    {
        var auditable = (IAuditable)entry.Entity;
        return auditable.CreatedDate != default ? auditable.CreatedDate
            : auditable.UpdatedDate != default ? auditable.UpdatedDate
            : DateTimeOffset.UtcNow;
    }
}
