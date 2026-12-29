using Dem.Anagrafiche.Registry;
using Dem.Infrastructure.Oracle.Data;
using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.Catalog;

internal sealed partial class CatalogProcedures
{
    private static readonly SemaphoreSlim HeaderColumnGate = new(1, 1);

    private static bool headerColumnReady;

    private static readonly SemaphoreSlim ExtractionColumnGate = new(1, 1);

    private static bool extractionColumnReady;

    private static async Task EnsureExtractionColumnAsync(MercurioDbContext database, CancellationToken cancellationToken)
    {
        if (extractionColumnReady)
        {
            return;
        }

        await ExtractionColumnGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (extractionColumnReady)
            {
                return;
            }

            await RequireColumnAsync(database, "MRC_DATIFLUSSO", "DTFL_IS_ESTRAZIONE", cancellationToken).ConfigureAwait(false);
            extractionColumnReady = true;
        }
        finally
        {
            ExtractionColumnGate.Release();
        }
    }

    private static async Task EnsureSchemaHeaderColumnAsync(MercurioDbContext database, CancellationToken cancellationToken)
    {
        await EnsureExtractionColumnAsync(database, cancellationToken).ConfigureAwait(false);
        if (headerColumnReady)
        {
            return;
        }

        await HeaderColumnGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (headerColumnReady)
            {
                return;
            }

            await RequireColumnAsync(database, "MRC_CAMPISCHEMA", "CMSC_IS_HEADER", cancellationToken).ConfigureAwait(false);
            headerColumnReady = true;
        }
        finally
        {
            HeaderColumnGate.Release();
        }
    }

    private static async Task EnsureLookupsAsync(MercurioDbContext database, CancellationToken cancellationToken)
    {
        await EnsureSchemaHeaderColumnAsync(database, cancellationToken).ConfigureAwait(false);
    }

    private static async Task RequireColumnAsync(MercurioDbContext database, string table, string column, CancellationToken cancellationToken)
    {
        if (table is not ("MRC_DATIFLUSSO" or "MRC_CAMPISCHEMA")
            || column is not ("DTFL_IS_ESTRAZIONE" or "CMSC_IS_HEADER"))
        {
            throw new InvalidOperationException("Colonna di catalogo non prevista.");
        }

        try
        {
            if (column == "DTFL_IS_ESTRAZIONE")
            {
                _ = await database.DatiFlusso.AsNoTracking().Select(row => row.Extraction).Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                _ = await database.CampiSchema.AsNoTracking().Select(row => row.IsHeader).Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new RegistryConstraintException("La colonna " + column + " non è disponibile. Il catalogo di produzione non viene alterato.");
        }
    }
}
