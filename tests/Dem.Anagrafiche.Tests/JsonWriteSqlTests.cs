using System.Data.Common;
using Dem.Infrastructure.Oracle;
using Dem.Infrastructure.Oracle.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Dem.Anagrafiche.Tests;

/// <summary>Senza un database si può almeno guardare l'SQL dei salvataggi: la connessione viene simulata e il comando fermato.</summary>
public sealed class JsonWriteSqlTests
{
    [Fact]
    public async Task DraftUpdate_ChecksTheRevisionReadBefore()
    {
        var row = new MrcJsonVersione { Id = 5, ProfileId = 1, Version = 2, Status = "B", Document = [1], Fingerprint = "x", Seq = 7 };

        var sql = await Capture(database =>
        {
            database.JsonVersioni.Attach(row);
            row.Document = [2];
            row.Seq = 8;
        });

        Assert.Matches("(?s)UPDATE \"MRC_JSONVERSIONI\" SET .*\"JPVR_DOCUMENT\" = :\\w+.*WHERE \"JPVR_ID\" = :\\w+ AND \\(\"JPVR_SEQ\" = :\\w+", sql);
        Assert.DoesNotContain("\"JPVR_FINGERPRINT\" =", sql, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DraftRemoval_ChecksTheRevisionToo()
    {
        var sql = await Capture(database => database.JsonVersioni.Remove(new MrcJsonVersione { Id = 5, Status = "B", Seq = 7 }));

        Assert.Matches("(?s)DELETE FROM \"MRC_JSONVERSIONI\"\\s+WHERE \"JPVR_ID\" = :\\w+ AND \\(\"JPVR_SEQ\" = :\\w+", sql);
    }

    [Fact]
    public async Task NewRow_LeavesTheIdToOracle()
    {
        var sql = await Capture(database => database.JsonProfili.Add(new MrcJsonProfilo { Name = "p", DeliveryTypeId = 1, Seq = 1, Active = true, Deleted = false, Hidden = false, IsSystem = false }));

        Assert.Contains("INSERT INTO \"MRC_JSONPROFILI\"", sql, StringComparison.Ordinal);
        Assert.Matches("(?s)RETURNING\\s+\"JPRF_ID\"", sql);
        Assert.DoesNotMatch("(?s)INSERT INTO \"MRC_JSONPROFILI\" \\([^)]*\"JPRF_ID\"[,)]", sql);
    }

    private static async Task<string> Capture(Action<MercurioDbContext> change)
    {
        var probe = new Probe();
        var options = new DbContextOptionsBuilder<MercurioDbContext>();
        options.UseMercurioOracle("User Id=MERCURIO;Password=x;Data Source=localhost/x");
        options.AddInterceptors(probe, new Offline());
        await using var database = new MercurioDbContext(options.Options);
        database.Database.AutoTransactionBehavior = AutoTransactionBehavior.Never;
        change(database);
        await Assert.ThrowsAnyAsync<Exception>(() => database.SaveChangesAsync());
        return probe.Sql ?? throw new InvalidOperationException("Nessun comando inviato.");
    }

    private sealed class Offline : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class Probe : DbCommandInterceptor
    {
        public string? Sql { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Sql = command.CommandText;
            throw new InvalidOperationException("Comando fermato di proposito.");
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Sql = command.CommandText;
            throw new InvalidOperationException("Comando fermato di proposito.");
        }
    }
}
