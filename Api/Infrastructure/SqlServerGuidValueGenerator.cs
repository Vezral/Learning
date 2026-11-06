using Api.Common;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace Api.Infrastructure;

/// <summary>Generates <see cref="IEntity.Id"/> when an entity is added.</summary>
public class SqlServerGuidValueGenerator : ValueGenerator<Guid>
{
    public override bool GeneratesTemporaryValues => false;

    public override Guid Next(EntityEntry entry) => SqlServerGuid.NewGuid(DateTimeOffset.UtcNow);
}
