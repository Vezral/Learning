using Api.Common;
using Api.Features.Tasks;
using Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Api.Tests.Infrastructure;

public class AppDbContextTests
{
    // Building the model and adding entities don't open a connection, so no database is needed.
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=unused").Options);

    [Fact]
    public void ModelContainsEveryEntity()
    {
        using var context = CreateContext();
        var entityTypes = typeof(AppDbContext).Assembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && type.IsAssignableTo(typeof(IEntity)));

        entityTypes.ShouldAllBe(type => context.Model.FindEntityType(type) != null);
    }

    [Fact]
    public void TaskItemMapsToTaskTable()
    {
        using var context = CreateContext();

        context.Model.FindEntityType(typeof(TaskItem))!.GetTableName().ShouldBe("Task");
    }

    [Fact]
    public void EntityIdsAndAuditDatesAreGeneratedOnAdd()
    {
        using var context = CreateContext();
        var entityType = context.Model.FindEntityType(typeof(TaskItem))!;

        string[] generated = [nameof(IEntity.Id), nameof(IAuditable.CreatedDate), nameof(IAuditable.UpdatedDate)];
        generated.ShouldAllBe(name => entityType.FindProperty(name)!.ValueGenerated == ValueGenerated.OnAdd);
    }

    [Fact]
    public void AddSetsIdAndEqualAuditDates()
    {
        using var context = CreateContext();
        var task = new TaskItem { Title = "Title" };

        ((IAppDbContext)context).Set<TaskItem>().Add(task);

        task.Id.ShouldNotBe(Guid.Empty);
        task.CreatedDate.ShouldNotBe(default);
        task.UpdatedDate.ShouldBe(task.CreatedDate);
    }
}
