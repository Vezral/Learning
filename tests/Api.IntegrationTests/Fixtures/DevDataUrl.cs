using Api.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Fixtures;

/// <summary>A GET endpoint's URL, its route parameters filled from the first row (by key) of the entity it returns:
/// each parameter from the entity property of the same name (<c>{id}</c> → <c>Id</c>).</summary>
public static class DevDataUrl
{
    public static async Task<string> CreateAsync(
        IServiceProvider services, RouteEndpoint endpoint, CancellationToken cancellationToken)
    {
        var pattern = endpoint.RoutePattern;
        var values = new RouteValueDictionary();
        if (pattern.Parameters.Count > 0)
        {
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = EntityOf(db, endpoint);
            var row = await FirstRowAsync(db, entity, endpoint, cancellationToken);
            foreach (var parameter in pattern.Parameters)
            {
                var property = entity.GetProperties()
                    .SingleOrDefault(p => p.Name.Equals(parameter.Name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidOperationException(
                        $"{endpoint.DisplayName}: no {entity.ClrType.Name} property for route parameter "
                        + $"'{parameter.Name}'; name it after one.");
                values[parameter.Name] = row[property.GetColumnName()];
            }
        }

        return services.GetRequiredService<TemplateBinderFactory>().Create(pattern).BindValues(values)
            ?? throw new InvalidOperationException($"{endpoint.DisplayName}: can't bind {pattern.RawText}.");
    }

    // The 200 response type (TypedResults set it), or its element type for a list.
    private static IEntityType EntityOf(AppDbContext db, RouteEndpoint endpoint)
    {
        var type = endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .FirstOrDefault(metadata => metadata.StatusCode == StatusCodes.Status200OK)?.Type;
        var element = type?.GetInterfaces()
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            ?.GetGenericArguments()[0];
        return (type is null ? null : db.Model.FindEntityType(element ?? type))
            ?? throw new InvalidOperationException(
                $"{endpoint.DisplayName}: has route parameters but its 200 response ({type?.Name ?? "none"}) "
                + "isn't an entity or a list of one.");
    }

    private static async Task<Dictionary<string, object>> FirstRowAsync(
        AppDbContext db, IEntityType entity, RouteEndpoint endpoint, CancellationToken cancellationToken)
    {
        var table = $"[{entity.GetSchema() ?? "dbo"}].[{entity.GetTableName()}]";
        var key = string.Join(", ", entity.FindPrimaryKey()!.Properties.Select(p => $"[{p.GetColumnName()}]"));

        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT TOP 1 * FROM {table} ORDER BY {key};";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException($"{endpoint.DisplayName}: {table} has no dev data; add a row.");
        }

        return Enumerable.Range(0, reader.FieldCount).ToDictionary(reader.GetName, reader.GetValue);
    }
}
