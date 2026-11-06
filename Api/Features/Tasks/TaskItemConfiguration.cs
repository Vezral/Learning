using Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Api.Features.Tasks;

/// <summary>Maps <see cref="TaskItem"/> to dbo.Task; must match Migrations/Schema.</summary>
public class TaskItemConfiguration : EntityTypeConfiguration<TaskItem>
{
    protected override void ConfigureEntity(EntityTypeBuilder<TaskItem> task)
    {
        task.ToTable("Task");
        task.Property(t => t.Title).HasMaxLength(TaskItem.TitleMaxLength);
    }
}
