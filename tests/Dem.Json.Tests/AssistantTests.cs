using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dem.Json.Tests;

/// <summary>L'assistente propone, il motore verifica: i casi di prova dicono se ciò che serve è davvero tra le proposte.</summary>
public sealed class AssistantTests
{
    public static TheoryData<string> Inbound() => [.. Directory.GetDirectories(TestFiles.Cases).Select(folder => Path.GetFileName(folder))];

    [Theory]
    [MemberData(nameof(Inbound))]
    public void EveryFieldOfTheCases_CanBeChosenFromTheCandidates(string name)
    {
        var profile = TestFiles.Profile(name);

        var analysis = Analyze(profile.Rows, TestFiles.Document(name));

        Assert.Contains(analysis.Structures, structure => structure.Rows.Select(row => row.List).SequenceEqual(profile.Rows.Select(row => row.List)));
        foreach (var field in profile.Fields.Where(field => field.Sources is { Count: > 0 }))
        {
            // Il collegamento può essere scritto in un altro modo: conta che dia gli stessi valori.
            var wanted = Column(profile, field.Sources!, name);
            Assert.True(
                wanted.All(string.IsNullOrEmpty) || analysis.Candidates.Any(candidate => candidate.Conflict is null && Column(profile, [candidate.Source, .. field.Sources!.Skip(1)], name).SequenceEqual(wanted)),
                name + ", " + field.Name + ": nessuna proposta dà " + string.Join(" | ", wanted));
        }
    }

    [Fact]
    public void DeliveryNote_IsProposedOneRowPerPiece()
    {
        var suggested = Analyze(null, TestFiles.Document("bolla-tracciato-v2")).Structures.Single(structure => structure.Suggested);

        Assert.Equal(["/item/skuDetails"], suggested.Rows.Select(row => row.List));
        Assert.Equal([2], suggested.Counts);
    }

    [Fact]
    public void DeliveryNote_ProposalsAreRightOrAbsent()
    {
        var profile = TestFiles.Profile("bolla-tracciato-v2");
        var analysis = Analyze(profile.Rows, TestFiles.Document("bolla-tracciato-v2"));

        var proposals = FieldMatcher.Propose([.. profile.Fields.Select(field => new FieldHint(field.Name, field.Type))], analysis.Candidates, []);

        var wrong = new List<string>();
        var right = 0;
        foreach (var (field, proposal) in profile.Fields.Zip(proposals).Where(pair => pair.Second.Chosen is not null))
        {
            var values = Column(profile, [analysis.Candidates[proposal.Chosen!.Value].Source], "bolla-tracciato-v2");
            if (field.Sources is not null && values.SequenceEqual(Column(profile, field.Sources, "bolla-tracciato-v2")))
            {
                right++;
            }
            else
            {
                wrong.Add(field.Name + " <- " + analysis.Candidates[proposal.Chosen.Value].Source);
            }
        }

        // La pezza fornitore va lasciata vuota: dal nome non si capisce, ma la proposta doppia lo segnala.
        Assert.StartsWith("BAU_MATPEZZAFORNITORE <- ", Assert.Single(wrong), StringComparison.Ordinal);
        Assert.Equal("shared", proposals.Single(proposal => proposal.Field == "BAU_MATPEZZAFORNITORE").Reason);
        Assert.True(right >= 9, "Proposte giuste: " + right);
    }


    /// <summary>Punti che i dati di esempio non bastano a spiegare: devono restare da scegliere, non essere indovinati.</summary>
    private static readonly Dictionary<string, string[]> Open = new()
    {
        // Il CSV ha una colonna con il codice e una con il valore: va scelto quale codice va dove.
        ["righe.csv"] = ["/item/lines/*/costAssignmentDetails/assignmentDriver/0/driverValue", "/item/lines/*/costAssignmentDetails/assignmentDriver/1/driverValue"],
        // Vuoti sia nel CSV sia nel messaggio: ogni colonna vuota andrebbe bene.
        ["senza-avvisi.csv"] = ["/result/message", "/result/amount"]
    };

    public static TheoryData<string, string, string> Outbound()
    {
        var cases = new TheoryData<string, string, string>();
        foreach (var folder in Directory.GetDirectories(TestFiles.OutputCases))
        {
            foreach (var document in JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "casi.json")))!["documents"]!.AsArray())
            {
                cases.Add(Path.GetFileName(folder), document!["csv"]!.GetValue<string>(), document["expected"]!.GetValue<string>());
            }
        }

        return cases;
    }

    /// <summary>Dal messaggio e dal suo CSV l'albero proposto deve già ridare il messaggio, a parte ciò che il CSV non contiene.</summary>
    [Theory]
    [MemberData(nameof(Outbound))]
    public void ProposedTree_RebuildsTheExample(string name, string csv, string expected)
    {
        var profile = TestFiles.OutputProfile(name);
        var message = File.ReadAllBytes(expected.Contains('/', StringComparison.Ordinal) ? Path.Combine(TestFiles.Root, expected) : Path.Combine(TestFiles.OutputCases, name, expected));
        var rows = File.ReadAllBytes(Path.Combine(TestFiles.OutputCases, name, csv));

        var analysis = MessageAnalyzer.Analyze(message, rows, profile.Csv, profile.Columns);
        var open = analysis.Hints.Where(hint => hint.Reason is null).Select(hint => hint.Place).ToList();

        Assert.Equal(Open.GetValueOrDefault(csv, []), open);
        if (open.Count == 0)
        {
            var preview = OutboundPreview.Run(profile with { Root = analysis.Root }, rows, message, null, new Dictionary<string, string>());
            Assert.Equal([], preview.Errors.Select(error => error + " " + error.Location));
            Assert.Equal([], preview.Differences);
        }
    }

    [Fact]
    public void Count_ProposalsFollowTheNamesWhenValuesAreEqual()
    {
        var message = File.ReadAllBytes(Path.Combine(TestFiles.Root, "JSON Mercurio - File di esempio", "Conformi allo swagger", "ControllatoContaParziale.json"));
        var rows = File.ReadAllBytes(Path.Combine(TestFiles.OutputCases, "conta", "parziale.csv"));

        var root = (ObjectNode)MessageAnalyzer.Analyze(message, rows, TestFiles.OutputProfile("conta").Csv, null).Root;

        // 5 - 2 fa 3 come la priorità: una somma che torna per caso non va proposta.
        Assert.Equal("3", ((ValueNode)root.Properties.Single(property => property.Name == "priority").Value).Constant);
        var columns = ColumnsOf(root);
        Assert.Contains("ALTEZZA_RISC", columns);
        Assert.Contains("Accorciamento_ordito", columns);
        Assert.Contains("BONIFICO_RISC", columns);
    }

    private static List<string> ColumnsOf(OutputNode node) => node switch
    {
        ObjectNode item => [.. item.Properties.SelectMany(property => ColumnsOf(property.Value))],
        RepeatNode repeat => [.. repeat.GroupBy, .. ColumnsOf(repeat.Item)],
        ListNode list => [.. list.Items.SelectMany(ColumnsOf)],
        ValueNode { Column: string column } => [column],
        _ => []
    };

    [Fact]
    public void LargeFile_IsAnalyzedInReasonableTime()
    {
        // 2.000 righe collegate a 2.000 articoli, con attributi: circa 1 MB.
        var rows = string.Join(',', Enumerable.Range(0, 2000).Select(i => $$"""{"line":{{i}},"sku":"S{{i}}","a":"x{{i}}","b":"y{{i}}","c":"z{{i}}","d":{{i}}.5,"attrs":[{"code":"lot","value":"L{{i}}"},{"code":"width","value":"{{i}}"}]}"""));
        var catalog = string.Join(',', Enumerable.Range(0, 2000).Select(i => $$$"""{"sku":"S{{{1999 - i}}}","p1":"a{{{i}}}","p2":"b{{{i}}}","p3":"c{{{i}}}","p4":"d{{{i}}}","nested":{"color":"C{{{i}}}","style":"T{{{i}}}"}}"""));
        var file = Encoding.UTF8.GetBytes($$$"""{"doc":"D1","lines":[{{{rows}}}],"catalog":[{{{catalog}}}]}""");

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var analysis = Analyze([new RowLevel("/lines")], file);

        Assert.Contains(analysis.Candidates, candidate => candidate.Source.Path == "/nested/color" && candidate.Conflict is null && candidate.Filled == candidate.Rows);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(15), "Tempo: " + watch.Elapsed);
    }

    [Fact]
    public void AmbiguousFormats_AreLeftToTheOperator()
    {
        Assert.Equal((true, "dd/MM/yyyy"), (ValueFormats.DatesOf(["01/02/2027"]).Ambiguous, ValueFormats.DatesOf(["01/02/2027"]).Formats[0]));
        Assert.Equal(["dd/MM/yyyy", "d/M/yyyy"], ValueFormats.DatesOf(["24/12/2026"]).Formats);
        Assert.False(ValueFormats.DatesOf(["24/12/2026"]).Ambiguous);
        Assert.True(ValueFormats.NumbersOf(["1.234"]).Ambiguous);
        Assert.Equal(new NumberFormat(",", "."), Assert.Single(ValueFormats.NumbersOf(["1.050,50", "3"]).Formats));
        Assert.Empty(ValueFormats.NumbersOf(["12E5"]).Formats);
    }

    [Fact]
    public void ListsWithoutACode_AreOfferedOnlyWhenTheirValuesAgree()
    {
        var analysis = Analyze([new RowLevel("/r")], """{"r":[{"a":1}],"x":[{"n":"1","v":"u"},{"n":"2","v":"u"}]}"""u8.ToArray());

        Assert.Null(analysis.Candidates.Single(candidate => candidate.Source.Path == "/v").Conflict);
        Assert.NotNull(analysis.Candidates.Single(candidate => candidate.Source.Path == "/n").Conflict);
    }

    private static DocumentAnalysis Analyze(IReadOnlyList<RowLevel>? rows, params byte[][] files) =>
        DocumentAnalyzer.Analyze([.. files.Select(file => (ReadOnlyMemory<byte>)file)], rows);

    /// <summary>Valori della colonna con una sorgente diversa, letti come testo.</summary>
    private static List<string?> Column(JsonProfile profile, IReadOnlyList<ValueSource> sources, string name)
    {
        var result = TestFiles.Convert(new JsonProfile("p", profile.Rows, [new FieldRule("X", sources)], new CsvFormat(Separator: "\u0001", UnsafeTextReplacement: " ")), Encoding.UTF8.GetString(TestFiles.Document(name)));
        return result.Status == ConversionStatus.Converted ? [.. result.Table!.Rows.Select(row => (string?)row.Values[0])] : ["errore: " + string.Join(" ", result.Errors)];
    }
}
