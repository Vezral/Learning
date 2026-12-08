using System.Runtime.CompilerServices;

namespace Migrations.IntegrationTests.DevData;

public class DevDataTests(SqlServerFixture sql)
{
    // Load into the current schema, export again: the same files. Fails if a script no longer runs, or if the schema
    // gained something the files don't have yet (a new column, a new table's rows).
    [Fact]
    public async Task ExportOfLoadedDataMatchesTheFiles()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var connectionString = sql.CreateEmptyDatabase();
        SchemaMigrator.Upgrade(connectionString).Successful.ShouldBeTrue();
        var exported = Path.Combine(Path.GetTempPath(), $"DevData_{Guid.NewGuid():N}");

        try
        {
            await Migrations.DevData.LoadAsync(connectionString, cancellationToken);
            await Migrations.DevData.ExportAsync(connectionString, exported, cancellationToken);

            Read(exported).ShouldBe(
                Read(SourceDirectory()),
                "src/Migrations/DevData is out of date: re-export it (README.md, \"Dev data\").");
        }
        finally
        {
            if (Directory.Exists(exported))
            {
                Directory.Delete(exported, recursive: true);
            }
        }
    }

    private static SortedDictionary<string, string> Read(string directory) =>
        new(Directory.EnumerateFiles(directory, "*.sql")
            .ToDictionary(file => Path.GetFileName(file), File.ReadAllText));

    private static string SourceDirectory([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "..", "src", "Migrations", "DevData"));
}
