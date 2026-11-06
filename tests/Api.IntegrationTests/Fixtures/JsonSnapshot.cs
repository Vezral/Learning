using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shouldly.Configuration;

namespace Api.IntegrationTests.Fixtures;

/// <summary>Formats response JSON for <c>ShouldMatchApproved</c>; configures where approved files live.</summary>
public static class JsonSnapshot
{
    // Matches .editorconfig (4 spaces, LF, final newline), so saving an approved file in an editor doesn't change it.
    // Relaxed escaping keeps characters like < readable; these are test files, not HTML.
    private static readonly JsonSerializerOptions _options = new()
    {
        WriteIndented = true,
        IndentSize = 4,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Format(JsonNode? json) => json?.ToJsonString(_options) + "\n";

    /// <summary>Snapshots/ next to the test; approve by copying .received.json over .approved.json.</summary>
    public static void Configure(ShouldMatchConfigurationBuilder builder) =>
        builder.SubFolder("Snapshots").WithFileExtension("json").NoDiff();
}
