using System.ComponentModel.DataAnnotations;
using Api.Common;
using Api.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Tasks;

/// <summary>Body of create and update; an update replaces both fields.</summary>
public record TaskRequest(
    [property: Required, StringLength(TaskItem.TitleMaxLength, MinimumLength = 1)] string Title,
    string? Description);

public class TaskEndpoints : IEndpoints
{
    public void Map(IEndpointRouteBuilder app)
    {
        var tasks = app.MapGroup("/tasks").WithTags("Tasks");

        tasks.MapGet("/", List).WithName("ListTasks");
        tasks.MapGet("/{id:guid}", Get).WithName("GetTask");
        tasks.MapPost("/", Create).WithName("CreateTask");
        tasks.MapPut("/{id:guid}", Update).WithName("UpdateTask");
        tasks.MapDelete("/{id:guid}", Delete).WithName("DeleteTask");
    }

    // Ids sort by creation time (SqlServerGuid), so this is oldest first, in clustered index order.
    private static async Task<Ok<List<TaskItem>>> List(IAppDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await db.Set<TaskItem>().AsNoTracking().OrderBy(t => t.Id).ToListAsync(cancellationToken));

    [TestRouteValue("id", "161b81a4-0dd9-7974-b948-01a1b600fced")]
    private static async Task<Results<Ok<TaskItem>, NotFound>> Get(
        Guid id, IAppDbContext db, CancellationToken cancellationToken) =>
        await db.Set<TaskItem>().FindAsync([id], cancellationToken) is { } task
            ? TypedResults.Ok(task)
            : TypedResults.NotFound();

    private static async Task<CreatedAtRoute<TaskItem>> Create(
        TaskRequest request, IAppDbContext db, CancellationToken cancellationToken)
    {
        var task = new TaskItem { Title = request.Title, Description = request.Description };

        db.Set<TaskItem>().Add(task);
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.CreatedAtRoute(task, "GetTask", new { id = task.Id });
    }

    private static async Task<Results<Ok<TaskItem>, NotFound>> Update(
        Guid id, TaskRequest request, IAppDbContext db, CancellationToken cancellationToken)
    {
        if (await db.Set<TaskItem>().FindAsync([id], cancellationToken) is not { } task)
        {
            return TypedResults.NotFound();
        }

        task.Title = request.Title;
        task.Description = request.Description;
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(task);
    }

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid id, IAppDbContext db, CancellationToken cancellationToken) =>
        await db.Set<TaskItem>().Where(t => t.Id == id).ExecuteDeleteAsync(cancellationToken) > 0
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
}
