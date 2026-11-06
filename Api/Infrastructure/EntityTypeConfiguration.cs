using Api.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Api.Infrastructure;

/// <summary>Base for every entity configuration: what all entities share, then <see cref="ConfigureEntity"/>.</summary>
public abstract class EntityTypeConfiguration<TEntity> : IEntityTypeConfiguration<TEntity>
    where TEntity : class, IEntity
{
    public void Configure(EntityTypeBuilder<TEntity> builder)
    {
        builder.Property(nameof(IEntity.Id)).ValueGeneratedOnAdd().HasValueGenerator<SqlServerGuidValueGenerator>();

        if (typeof(TEntity).IsAssignableTo(typeof(IAuditable)))
        {
            // UpdatedDate changes on every update too (UpdatedDateInterceptor).
            builder.Property(nameof(IAuditable.CreatedDate))
                .ValueGeneratedOnAdd().HasValueGenerator<AuditDateValueGenerator>();
            builder.Property(nameof(IAuditable.UpdatedDate))
                .ValueGeneratedOnAdd().HasValueGenerator<AuditDateValueGenerator>();
        }

        ConfigureEntity(builder);
    }

    protected abstract void ConfigureEntity(EntityTypeBuilder<TEntity> builder);
}
