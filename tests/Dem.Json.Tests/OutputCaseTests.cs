using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dem.Json.Tests;

/// <summary>
/// Ogni cartella in <c>CasiUscita</c> contiene un profilo e un file <c>casi.json</c> con i CSV da convertire,
/// i JSON attesi, i riferimenti già conservati e, se c'è, il contratto da rispettare.
/// </summary>
public sealed class OutputCaseTests
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static TheoryData<string, string> Documents()
    {
        var documents = new TheoryData<string, string>();
        foreach (var folder in Directory.GetDirectories(TestFiles.OutputCases))
        {
            foreach (var document in Read(Path.GetFileName(folder)).Documents)
            {
                documents.Add(Path.GetFileName(folder), document.Csv);
            }
        }

        return documents;
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void Case_RebuildsTheExpectedJson(string name, string csv)
    {
        var definition = Read(name);
        var document = definition.Documents.Single(item => item.Csv == csv);

        var result = Convert(name, csv);

        Assert.Equal([], result.Errors.Select(error => error + " " + error.Location));
        Assert.Equal(ConversionStatus.Converted, result.Status);
        var expected = JsonNode.Parse(File.ReadAllText(Resolve(name, document.Expected)));
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(result.Json)), "Ottenuto: " + System.Text.Encoding.UTF8.GetString(result.Json!));
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void Case_ProfileSurvivesSaving(string name, string csv)
    {
        var text = JsonProfileSerializer.Serialize(TestFiles.OutputProfile(name));

        Assert.Equal(text, JsonProfileSerializer.Serialize(JsonProfileSerializer.DeserializeOutput(text)));
        Assert.Equal(Convert(name, csv).Json, Convert(name, csv, JsonProfileSerializer.DeserializeOutput(text)).Json);
    }

    internal static JsonBuildResult Convert(string name, string csv, JsonOutputProfile? profile = null) =>
        Convert(name, File.ReadAllBytes(Path.Combine(TestFiles.OutputCases, name, csv)), profile);

    internal static JsonBuildResult Convert(string name, byte[] csv, JsonOutputProfile? profile = null)
    {
        var definition = Read(name);
        var contract = definition.Contract is null ? null : JsonContract.Load(File.ReadAllBytes(Resolve(name, definition.Contract.File)), definition.Contract.Schema);
        return new CsvToJsonConverter(profile ?? TestFiles.OutputProfile(name), contract).Convert(csv, new ReferenceSet(definition.References ?? []));
    }

    private static Definition Read(string name) =>
        JsonSerializer.Deserialize<Definition>(File.ReadAllText(Path.Combine(TestFiles.OutputCases, name, "casi.json")), Options)!;

    // Un percorso con cartella parte dalla radice del repository, un nome semplice dalla cartella del caso.
    private static string Resolve(string name, string file) =>
        file.Contains('/', StringComparison.Ordinal) ? Path.Combine(TestFiles.Root, file) : Path.Combine(TestFiles.OutputCases, name, file);

    private sealed record Definition(IReadOnlyList<Sample> Documents, ContractFile? Contract, IReadOnlyList<ReferenceValue>? References);

    private sealed record Sample(string Csv, string Expected);

    private sealed record ContractFile(string File, string Schema);
}
