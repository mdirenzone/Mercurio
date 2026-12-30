using System.Text;

namespace Dem.Json.Tests;

/// <summary>
/// Ogni cartella in <c>Casi</c> è un cliente o un formato: profilo, documento e CSV atteso, scritto a mano.
/// Un caso nuovo si aggiunge senza modificare codice.
/// </summary>
public sealed class CaseTests
{
    public static TheoryData<string> Names()
    {
        var names = new TheoryData<string>();
        foreach (var folder in Directory.GetDirectories(TestFiles.Cases))
        {
            names.Add(Path.GetFileName(folder));
        }

        return names;
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Case_ProducesTheExpectedCsv(string name)
    {
        var profile = TestFiles.Profile(name);

        var result = new JsonToCsvConverter(profile).Convert(TestFiles.Document(name));

        Assert.Equal([], result.Errors.Select(error => error.ToString()));
        Assert.Equal(ConversionStatus.Converted, result.Status);
        var encoding = profile.Csv.Encoding == CsvEncoding.Windows1252
            ? CodePagesEncodingProvider.Instance.GetEncoding(1252)!
            : new UTF8Encoding(false);
        // Git può cambiare gli a capo del file atteso: qui conta il contenuto, gli a capo hanno un test dedicato.
        var expected = File.ReadAllText(Path.Combine(TestFiles.Cases, name, "atteso.csv")).ReplaceLineEndings("\n");
        Assert.Equal(expected, encoding.GetString(result.Csv!).TrimStart('\uFEFF').ReplaceLineEndings("\n"));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Case_ProfileSurvivesSaving(string name)
    {
        var text = JsonProfileSerializer.Serialize(TestFiles.Profile(name));

        Assert.Equal(text, JsonProfileSerializer.Serialize(JsonProfileSerializer.Deserialize(text)));
        var reloaded = new JsonToCsvConverter(JsonProfileSerializer.Deserialize(text)).Convert(TestFiles.Document(name));
        Assert.Equal(new JsonToCsvConverter(TestFiles.Profile(name)).Convert(TestFiles.Document(name)).Csv, reloaded.Csv);
    }
}
