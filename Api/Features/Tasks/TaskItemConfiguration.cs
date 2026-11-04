using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Api.Features.Tasks;

/// <summary>Maps <see cref="TaskItem"/> to dbo.Task; must match Migrations/Schema.</summary>
public class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    public void Configure(EntityTypeBuilder<TaskItem> task)
    {
        task.ToTable("Task");
        // Set by the app (SqlServerGuid), not by the database.
        task.Property(t => t.Id).ValueGeneratedNever();
        task.Property(t => t.Title).HasMaxLength(TaskItem.TitleMaxLength);
    }
}
