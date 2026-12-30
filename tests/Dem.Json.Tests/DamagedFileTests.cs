using System.Text;

namespace Dem.Json.Tests;

public sealed class DamagedFileTests
{
    // Pezzi scelti per finire spesso in un JSON ancora leggibile ma con contenuto inatteso.
    private static readonly string[] Fragments = ["null", "[]", "{}", "\"\"", "-1", "1e999", "\"\\ud800\"", "{\"\\ud800\":1}", "[[1]]", "true", ",", "\"", "\\", "\u0000", "è"];

    [Theory]
    [MemberData(nameof(CaseTests.Names), MemberType = typeof(CaseTests))]
    public void DamagedFile_AlwaysGetsAnOutcome(string name)
    {
        var converter = new JsonToCsvConverter(TestFiles.Profile(name));
        var original = Encoding.UTF8.GetString(TestFiles.Document(name));
        var random = new Random(20261229);
        var reached = new HashSet<ConversionStatus>();
        for (var i = 0; i < 2000; i++)
        {
            var start = random.Next(original.Length);
            // Metà delle volte si sostituisce un valore intero, per superare la lettura e provare l'estrazione.
            var colon = original.IndexOf(": ", start, StringComparison.Ordinal);
            var end = Math.Min(original.Length, start + random.Next(6));
            if (i % 2 == 0 && colon >= 0)
            {
                start = colon + 2;
                end = original.IndexOfAny([',', '\n', '\r'], start);
            }

            var damaged = original[..start] + Fragments[random.Next(Fragments.Length)] + original[end..];

            var result = converter.Convert(Encoding.UTF8.GetBytes(damaged));

            reached.Add(result.Status);
            Assert.Equal(result.Status == ConversionStatus.Converted, result.Csv is not null);
            Assert.Equal(result.Status == ConversionStatus.Rejected, result.ErrorCount > 0);
        }

        Assert.Contains(ConversionStatus.Rejected, reached);
        Assert.Contains(ConversionStatus.Converted, reached);
    }
}
