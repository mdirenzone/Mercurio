using Dem.Infrastructure.Oracle;
using Dem.Infrastructure.Oracle.Data;
using Microsoft.EntityFrameworkCore;

namespace Dem.Anagrafiche.Tests;

public sealed class FlagSqlTests
{
    [Fact]
    public void BooleanSql_UsesZeroAndOne()
    {
        var options = new DbContextOptionsBuilder<MercurioDbContext>();
        options.UseMercurioOracle("User Id=MERCURIO;Password=x;Data Source=localhost/x");
        using var database = new MercurioDbContext(options.Options);

        var queries = new[]
        {
            database.Output.Where(row => row.Deleted != true).ToQueryString(),
            database.Flussi.Where(row => row.Deleted != true).ToQueryString(),
            database.Schemi.Where(row => row.Deleted != true).ToQueryString(),
            database.FormatiDocumento.Select(row => row.Id > 0).ToQueryString(),
        };

        foreach (var sql in queries)
        {
            Assert.DoesNotContain("FALSE", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("TRUE", sql, StringComparison.OrdinalIgnoreCase);
        }
    }
}
