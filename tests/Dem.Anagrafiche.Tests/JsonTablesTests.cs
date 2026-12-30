using System.Text.RegularExpressions;
using Dem.Infrastructure.Oracle;
using Dem.Infrastructure.Oracle.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dem.Anagrafiche.Tests;

/// <summary>Lo script lo esegue una persona e il programma non crea tabelle: se le due definizioni divergono, lo si deve sapere prima.</summary>
public sealed partial class JsonTablesTests
{
    [Theory]
    [InlineData(typeof(MrcJsonContratto), 16)]
    [InlineData(typeof(MrcJsonProfilo), 16)]
    [InlineData(typeof(MrcJsonVersione), 18)]
    public void Script_MatchesTheModel(Type type, int columns)
    {
        using var database = Database();
        var entity = database.Model.FindEntityType(type)!;
        var table = StoreObjectIdentifier.Create(entity, StoreObjectType.Table)!.Value;
        var script = File.ReadAllText(Path.Combine(JsonProfileServiceTests.Root(), "docs", "proposta-tabelle-profili-json-oracle.sql"));
        var body = Regex.Match(script, "CREATE TABLE " + table.Name + @" \((.*?)\n\);", RegexOptions.Singleline).Groups[1].Value;
        var written = ColumnLine().Matches(body).ToDictionary(match => match.Groups[1].Value, match => (Type: match.Groups[2].Value, Tail: match.Groups[3].Value));

        var expected = entity.GetProperties().ToDictionary(property => property.GetColumnName(table)!, property => property);

        Assert.Equal(columns, expected.Count);
        Assert.Equal(expected.Keys.Order(), written.Keys.Order());
        foreach (var (name, property) in expected)
        {
            // GetColumnType toglie CHAR o BYTE: serve il tipo scritto nella mappatura.
            Assert.Equal(name + " " + (property.ClrType == typeof(bool?) ? "NUMBER(1,0)" : (string)property.FindAnnotation(RelationalAnnotationNames.ColumnType)!.Value!), name + " " + written[name].Type);
            if (!property.IsNullable)
            {
                Assert.Contains("NOT NULL", written[name].Tail, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void Script_OnlyCreatesNewObjects()
    {
        var script = File.ReadAllText(Path.Combine(JsonProfileServiceTests.Root(), "docs", "proposta-tabelle-profili-json-oracle.sql"));
        var statements = string.Join('\n', script.Split('\n').Where(line => !line.TrimStart().StartsWith("--", StringComparison.Ordinal)));

        Assert.DoesNotMatch(@"(?im)^\s*(DROP|ALTER|DELETE|UPDATE|INSERT|TRUNCATE|GRANT|MERGE)\b", statements);
        Assert.All(script, character => Assert.True(char.IsAscii(character)));
        // Oltre 128 caratteri Oracle rifiuta il nome; oltre 30 lo rifiutano le versioni più vecchie.
        Assert.All(Regex.Matches(statements, @"\b(?:MRC|PK|FK|UK|UX|CK|NDX|JCNT|JPRF|JPVR)_\w+"), match => Assert.True(match.Length <= 30, match.Value));
    }

    [Fact]
    public void ReadQueries_AreValidForOracle19()
    {
        using var database = Database();
        var queries = new[]
        {
            Dem.Infrastructure.Oracle.JsonProfiles.JsonProfileStore.Profiles(database).ToQueryString(),
            Dem.Infrastructure.Oracle.JsonProfiles.JsonContractStore.UsedBy(database, 1).ToQueryString(),
        };

        foreach (var sql in queries)
        {
            Assert.DoesNotMatch(@"(?i)\b(TRUE|FALSE)\b", sql);
            // Gli elenchi non devono trascinarsi i documenti.
            Assert.DoesNotContain("DOCUMENT\"", sql, StringComparison.Ordinal);
        }

        Assert.Contains("LEFT JOIN", queries[0], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(typeof(MrcJsonProfilo))]
    [InlineData(typeof(MrcJsonVersione))]
    public void Revision_ProtectsEveryWrite(Type type)
    {
        using var database = Database();

        Assert.Equal("Seq", Assert.Single(database.Model.FindEntityType(type)!.GetProperties(), property => property.IsConcurrencyToken).Name);
    }

    private static MercurioDbContext Database()
    {
        var options = new DbContextOptionsBuilder<MercurioDbContext>();
        options.UseMercurioOracle("User Id=MERCURIO;Password=x;Data Source=localhost/x");
        return new MercurioDbContext(options.Options);
    }

    [GeneratedRegex(@"(?m)^    (J[A-Z]+_\w+) +([A-Z0-9]+(?:\([^)]*\))?)(.*)$")]
    private static partial Regex ColumnLine();
}
