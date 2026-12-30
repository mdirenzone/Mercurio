using System.Text;

namespace Dem.Json.Tests;

internal static class TestFiles
{
    public static string Root { get; } = FindRoot();

    public static string Cases { get; } = Path.Combine(Root, "tests", "Dem.Json.Tests", "Casi");

    public static string OutputCases { get; } = Path.Combine(Root, "tests", "Dem.Json.Tests", "CasiUscita");

    public static JsonOutputProfile OutputProfile(string name) =>
        JsonProfileSerializer.DeserializeOutput(File.ReadAllText(Path.Combine(OutputCases, name, "profilo.json")));

    public static JsonProfile Profile(string name) =>
        JsonProfileSerializer.Deserialize(File.ReadAllText(Path.Combine(Cases, name, "profilo.json")));

    public static byte[] Document(string name) => File.ReadAllBytes(Path.Combine(Cases, name, "documento.json"));

    public static ConversionResult Convert(JsonProfile profile, string json) =>
        new JsonToCsvConverter(profile).Convert(Encoding.UTF8.GetBytes(json));

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Dem.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new DirectoryNotFoundException("Cartella del repository non trovata.");
    }
}
