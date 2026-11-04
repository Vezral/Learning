namespace Api.Features.Tasks;

/// <summary>A row of dbo.Task (Migrations/Schema/0001_CreateTaskTable.sql).</summary>
public class TaskItem
{
    public const int TitleMaxLength = 100;

    public Guid Id { get; set; }

    public required string Title { get; set; }

    public string? Description { get; set; }

    public DateTimeOffset CreatedDate { get; set; }

    public DateTimeOffset UpdatedDate { get; set; }
}
