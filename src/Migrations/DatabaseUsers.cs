using System.Text.RegularExpressions;
using DbUp;
using DbUp.Helpers;
using Microsoft.Extensions.Configuration;

namespace Migrations;

/// <summary>Runs each Permissions/NNNN_&lt;Key&gt;User.sql, every time, as the database user of Identities:&lt;Key&gt;.
/// </summary>
public static partial class DatabaseUsers
{
    private const string Prefix = ".Permissions.";

    /// <summary>False if a script failed; a script whose identity isn't configured (e.g. locally) is skipped.</summary>
    public static bool Apply(string connectionString, IConfiguration config)
    {
        foreach (var script in Scripts())
        {
            var key = KeyOf(script);
            var identity = config.GetSection($"Identities:{key}");
            if (string.IsNullOrEmpty(identity["Name"]) || string.IsNullOrEmpty(identity["ClientId"]))
            {
                Console.WriteLine($"Identities:{key}:Name / ClientId not set: skipping {script}.");
                continue;
            }

            var result = DeployChanges.To
                .SqlDatabase(connectionString)
                .WithScriptsEmbeddedInAssembly(typeof(DatabaseUsers).Assembly, name => name == script)
                .JournalTo(new NullJournal())
                .WithVariable("IdentityName", identity["Name"])
                .WithVariable("IdentityClientId", identity["ClientId"])
                .LogToConsole()
                .Build()
                .PerformUpgrade();

            if (!result.Successful)
            {
                Console.Error.WriteLine($"Failed in {script}: {result.Error}");
                return false;
            }
        }

        return true;
    }

    /// <summary>Embedded resource names of the permission scripts, in name order.</summary>
    public static IEnumerable<string> Scripts() => typeof(DatabaseUsers).Assembly.GetManifestResourceNames()
        .Where(name => name.Contains(Prefix, StringComparison.Ordinal))
        .Order(StringComparer.Ordinal);

    /// <summary>"App" for Migrations.Permissions.0001_AppUser.sql.</summary>
    public static string KeyOf(string script)
    {
        var fileName = script[(script.IndexOf(Prefix, StringComparison.Ordinal) + Prefix.Length)..];
        return ScriptName().Match(fileName) is { Success: true } match
            ? match.Groups["key"].Value
            : throw new InvalidOperationException($"{fileName}: name permission scripts NNNN_<Key>User.sql.");
    }

    [GeneratedRegex(@"^\d{4}_(?<key>[A-Za-z0-9]+)User\.sql$")]
    private static partial Regex ScriptName();
}
