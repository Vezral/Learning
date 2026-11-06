using System.Net;
using System.Net.Http.Json;
using Api.Features.Tasks;

namespace Api.IntegrationTests.Features.Tasks;

/// <summary>Each test starts with an empty database (no tasks, not even the migrations' seed row).</summary>
public class TaskEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreateReturnsTaskWithLocationAndEqualDates()
    {
        var response = await _client.PostAsJsonAsync("/tasks", new TaskRequest("Create", "Details"), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var task = await ReadTaskAsync(response);
        (task.Title, task.Description).ShouldBe(("Create", "Details"));
        task.UpdatedDate.ShouldBe(task.CreatedDate);
        response.Headers.Location!.ToString().ShouldEndWith($"/tasks/{task.Id}");
    }

    [Fact]
    public async Task CreateRejectsEmptyTitle()
    {
        var response = await _client.PostAsJsonAsync("/tasks", new TaskRequest("", null), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetReturnsCreatedTask()
    {
        var created = await CreateAsync("Get", "Details");

        var task = await _client.GetFromJsonAsync<TaskResponse>($"/tasks/{created.Id}", CancellationToken);

        task.ShouldBe(created);
    }

    [Fact]
    public async Task GetReturnsNotFoundForUnknownId()
    {
        var response = await _client.GetAsync($"/tasks/{Guid.NewGuid()}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ListReturnsAllTasksInCreationOrder()
    {
        var first = await CreateAsync("List first", null);
        var second = await CreateAsync("List second", "Details");

        var tasks = await _client.GetFromJsonAsync<List<TaskResponse>>("/tasks", CancellationToken);

        tasks.ShouldBe([first, second]);
    }

    [Fact]
    public async Task UpdateReplacesFieldsAndUpdatedDateOnly()
    {
        var created = await CreateAsync("Update", null);

        var response = await _client.PutAsJsonAsync(
            $"/tasks/{created.Id}", new TaskRequest("Updated", "New details"), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var task = await ReadTaskAsync(response);
        (task.Title, task.Description).ShouldBe(("Updated", "New details"));
        task.CreatedDate.ShouldBe(created.CreatedDate);
        task.UpdatedDate.ShouldBeGreaterThan(created.UpdatedDate);
    }

    [Fact]
    public async Task UpdateReturnsNotFoundForUnknownId()
    {
        var response = await _client.PutAsJsonAsync(
            $"/tasks/{Guid.NewGuid()}", new TaskRequest("Missing", null), CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteRemovesTask()
    {
        var created = await CreateAsync("Delete", null);

        var deleted = await _client.DeleteAsync($"/tasks/{created.Id}", CancellationToken);
        var get = await _client.GetAsync($"/tasks/{created.Id}", CancellationToken);
        var deletedAgain = await _client.DeleteAsync($"/tasks/{created.Id}", CancellationToken);

        (deleted.StatusCode, get.StatusCode, deletedAgain.StatusCode)
            .ShouldBe((HttpStatusCode.NoContent, HttpStatusCode.NotFound, HttpStatusCode.NotFound));
    }

    private async Task<TaskResponse> CreateAsync(string title, string? description)
    {
        var response = await _client.PostAsJsonAsync("/tasks", new TaskRequest(title, description), CancellationToken);
        response.EnsureSuccessStatusCode();
        return await ReadTaskAsync(response);
    }

    private static async Task<TaskResponse> ReadTaskAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<TaskResponse>(CancellationToken))!;

    /// <summary>The API's task JSON; <see cref="TaskItem"/> itself has private setters.</summary>
    private sealed record TaskResponse(
        Guid Id, string Title, string? Description, DateTimeOffset CreatedDate, DateTimeOffset UpdatedDate);
}
