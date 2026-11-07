using System.Globalization;
using Microsoft.Data.SqlClient;

namespace Migrations;

/// <summary>Local development data: DevData/&lt;schema&gt;.&lt;table&gt;.sql, exported from a local database and
/// loaded into a new one.</summary>
public static class DevData
{
    private const string Header = "-- Exported by `just db-export-dev-data`; export again rather than edit.";
    private static readonly string _resourcePrefix = typeof(DevData).Namespace + ".DevData.";

    /// <summary>Runs every table's script, parents first, in one transaction; tables without one stay empty.</summary>
    public static async Task LoadAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        foreach (var table in await DatabaseSchema.ReadAsync(connection, cancellationToken, transaction))
        {
            var resource = $"{_resourcePrefix}{table.Name}.sql";
            await using var stream = typeof(DevData).Assembly.GetManifestResourceStream(resource);
            if (stream is null)
            {
                continue;
            }

            using var reader = new StreamReader(stream);
            var script = await reader.ReadToEndAsync(cancellationToken);
            await using var command = new SqlCommand(script, connection, transaction);
            await command.ExecuteNonQueryAsync(cancellationToken);
            Console.WriteLine($"Loaded dev data into {table.Name}.");
        }

        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Rewrites <paramref name="directory"/> with one script per non-empty table: an INSERT per row, in
    /// primary key order, so a new export only changes the rows that changed.</summary>
    public static async Task ExportAsync(string connectionString, string directory, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        var scripts = new Dictionary<string, string>();
        foreach (var table in await DatabaseSchema.ReadAsync(connection, cancellationToken))
        {
            if (await ScriptAsync(connection, table, cancellationToken) is { } script)
            {
                scripts[$"{table.Name}.sql"] = script;
            }
        }

        Directory.CreateDirectory(directory);
        foreach (var file in Directory.EnumerateFiles(directory, "*.sql"))
        {
            File.Delete(file);
        }

        foreach (var (name, script) in scripts)
        {
            await File.WriteAllTextAsync(Path.Combine(directory, name), script, cancellationToken);
            Console.WriteLine($"Exported {name}.");
        }
    }

    private static async Task<string?> ScriptAsync(
        SqlConnection connection, DbTable table, CancellationToken cancellationToken)
    {
        var columns = table.Insertable.ToList();
        var key = columns.Where(column => column.KeyOrdinal > 0).OrderBy(column => column.KeyOrdinal).ToList();
        var columnList = string.Join(", ", columns.Select(column => $"[{column.Name}]"));
        var orderBy = string.Join(", ", (key.Count > 0 ? key : columns).Select(column => $"[{column.Name}]"));

        var inserts = new List<string>();
        var query = $"SELECT {columnList} FROM {table.Quoted} ORDER BY {orderBy};";
        await using (var command = new SqlCommand(query, connection))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var values = columns.Select((column, i) => Literal(table, column, reader.GetValue(i)));
                inserts.Add($"INSERT INTO {table.Quoted} ({columnList}) VALUES ({string.Join(", ", values)});");
            }
        }

        if (inserts.Count == 0)
        {
            return null;
        }

        var identity = columns.Any(column => column.IsIdentity);
        List<string> lines =
        [
            Header,
            .. identity ? [$"SET IDENTITY_INSERT {table.Quoted} ON;"] : Array.Empty<string>(),
            .. inserts,
            .. identity ? [$"SET IDENTITY_INSERT {table.Quoted} OFF;"] : Array.Empty<string>(),
        ];
        return string.Join("\n", lines) + "\n";
    }

    private static string Literal(DbTable table, DbColumn column, object value) => value switch
    {
        DBNull => "NULL",
        string text => $"N'{text.Replace("'", "''", StringComparison.Ordinal)}'",
        Guid guid => $"'{guid}'",
        bool flag => flag ? "1" : "0",
        DateTimeOffset date => Invariant($"'{date:yyyy-MM-ddTHH:mm:ss.FFFFFFFzzz}'"),
        DateTime date when column.Type == "date" => Invariant($"'{date:yyyy-MM-dd}'"),
        DateTime date => Invariant($"'{date:yyyy-MM-ddTHH:mm:ss.FFFFFFF}'"),
        TimeSpan time => Invariant($"'{time:hh\\:mm\\:ss\\.FFFFFFF}'"),
        byte[] bytes => "0x" + Convert.ToHexString(bytes),
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        float number => number.ToString("R", CultureInfo.InvariantCulture),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => throw new NotSupportedException(
            $"{table.Name}.{column.Name}: can't export a {column.Type} ({value.GetType().Name}); add it to DevData."),
    };

    private static string Invariant(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);
}
