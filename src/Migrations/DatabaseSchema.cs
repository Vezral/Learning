using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;

namespace Migrations;

/// <summary>A column; <see cref="KeyOrdinal"/> is its position in the primary key, 0 if not in it.</summary>
public sealed record DbColumn(
    string Name,
    string Type,
    int MaxLength,
    int Scale,
    bool IsNullable,
    bool IsIdentity,
    bool IsGenerated,
    int KeyOrdinal);

public sealed record DbForeignKey(
    string ReferencedTable, IReadOnlyList<(string Column, string ReferencedColumn)> Columns);

/// <summary>A table; <see cref="Name"/> is "schema.table", also its data files' name.</summary>
public sealed record DbTable(string Name, IReadOnlyList<DbColumn> Columns, IReadOnlyList<DbForeignKey> ForeignKeys)
{
    public string Quoted => "[" + Name.Replace(".", "].[", StringComparison.Ordinal) + "]";

    /// <summary>Columns an INSERT sets: not computed or rowversion.</summary>
    public IEnumerable<DbColumn> Insertable => Columns.Where(column => !column.IsGenerated);
}

/// <summary>The application's tables (all but <see cref="SystemTables"/>), parents first.</summary>
public static class DatabaseSchema
{
    /// <summary>Not application data: the DbUp journal.</summary>
    public static IReadOnlyList<string> SystemTables { get; } = ["dbo.SchemaVersions"];

    private const string ColumnsQuery = """
        SELECT OBJECT_SCHEMA_NAME(c.object_id) + '.' + OBJECT_NAME(c.object_id), c.name, TYPE_NAME(c.system_type_id),
               c.max_length, c.scale, c.is_nullable, c.is_identity, c.is_computed, ISNULL(ic.key_ordinal, 0)
        FROM sys.columns c
        JOIN sys.tables t ON t.object_id = c.object_id
        LEFT JOIN sys.indexes i ON i.object_id = c.object_id AND i.is_primary_key = 1
        LEFT JOIN sys.index_columns ic
            ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.column_id = c.column_id
        WHERE t.is_ms_shipped = 0
        ORDER BY c.object_id, c.column_id;
        """;

    // One row per column of a foreign key, the key's columns consecutive.
    private const string ForeignKeysQuery = """
        SELECT fkc.constraint_object_id,
               OBJECT_SCHEMA_NAME(fkc.parent_object_id) + '.' + OBJECT_NAME(fkc.parent_object_id), pc.name,
               OBJECT_SCHEMA_NAME(fkc.referenced_object_id) + '.' + OBJECT_NAME(fkc.referenced_object_id), rc.name
        FROM sys.foreign_key_columns fkc
        JOIN sys.columns pc ON pc.object_id = fkc.parent_object_id AND pc.column_id = fkc.parent_column_id
        JOIN sys.columns rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id
        ORDER BY fkc.constraint_object_id, fkc.constraint_column_id;
        """;

    public static async Task<IReadOnlyList<DbTable>> ReadAsync(
        SqlConnection connection, CancellationToken cancellationToken, SqlTransaction? transaction = null)
    {
        var columns = new Dictionary<string, List<DbColumn>>();
        await foreach (var row in QueryAsync(connection, transaction, ColumnsQuery, cancellationToken))
        {
            var type = (string)row[2];
            var maxLength = (short)row[3];
            if (!columns.TryGetValue((string)row[0], out var tableColumns))
            {
                columns[(string)row[0]] = tableColumns = [];
            }

            tableColumns.Add(new DbColumn(
                Name: (string)row[1],
                Type: type,
                MaxLength: maxLength == -1 ? int.MaxValue : type is "nvarchar" or "nchar" ? maxLength / 2 : maxLength,
                Scale: (byte)row[4],
                IsNullable: (bool)row[5],
                IsIdentity: (bool)row[6],
                IsGenerated: (bool)row[7] || type == "timestamp",
                KeyOrdinal: (byte)row[8]));
        }

        var foreignKeyRows = new List<object[]>();
        await foreach (var row in QueryAsync(connection, transaction, ForeignKeysQuery, cancellationToken))
        {
            foreignKeyRows.Add(row);
        }

        var foreignKeys = foreignKeyRows
            .GroupBy(row => (int)row[0])
            .Select(key => (Table: (string)key.First()[1], ForeignKey: new DbForeignKey(
                (string)key.First()[3], [.. key.Select(row => ((string)row[2], (string)row[4]))])))
            .ToList();

        var tables = columns
            .Where(table => !SystemTables.Contains(table.Key))
            .Select(table => new DbTable(
                table.Key,
                table.Value,
                [.. foreignKeys.Where(fk => fk.Table == table.Key).Select(fk => fk.ForeignKey)]))
            .OrderBy(table => table.Name, StringComparer.Ordinal)
            .ToList();

        return InForeignKeyOrder(tables);
    }

    // Ties by name, so the order never depends on object ids.
    private static List<DbTable> InForeignKeyOrder(List<DbTable> tables)
    {
        var ordered = new List<DbTable>();
        while (ordered.Count < tables.Count)
        {
            var next = tables.FirstOrDefault(table => !ordered.Contains(table) && table.ForeignKeys.All(fk =>
                    fk.ReferencedTable == table.Name || ordered.Any(parent => parent.Name == fk.ReferencedTable)))
                ?? throw new NotSupportedException("Foreign key cycle between "
                    + string.Join(", ", tables.Except(ordered).Select(table => table.Name)));
            ordered.Add(next);
        }

        return ordered;
    }

    private static async IAsyncEnumerable<object[]> QueryAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        string query,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(query, connection, transaction);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var values = new object[reader.FieldCount];
            reader.GetValues(values);
            yield return values;
        }
    }
}
