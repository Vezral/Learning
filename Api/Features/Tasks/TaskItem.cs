using Api.Common;

namespace Api.Features.Tasks;

/// <summary>A row of dbo.Task (Migrations/Schema/0001_CreateTaskTable.sql).</summary>
public class TaskItem : IEntity, IAuditable
{
    public const int TitleMaxLength = 100;

    public Guid Id { get; private set; }

    public required string Title { get; set; }

    public string? Description { get; set; }

    public DateTimeOffset CreatedDate { get; private set; }

    public DateTimeOffset UpdatedDate { get; private set; }
}
