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

            await database.Database.ExecuteSqlRawAsync(
                """
                BEGIN
                  BEGIN
                    EXECUTE IMMEDIATE 'ALTER TABLE MRC_DATIFLUSSO ADD (DTFL_IS_ESTRAZIONE NUMBER(1) DEFAULT 0)';
                  EXCEPTION
                    WHEN OTHERS THEN
                      IF SQLCODE != -1430 THEN
                        RAISE;
                      END IF;
                  END;
                  UPDATE MRC_DATIFLUSSO SET DTFL_IS_ESTRAZIONE = 0 WHERE DTFL_IS_ESTRAZIONE IS NULL;
                END;
                """,
                cancellationToken).ConfigureAwait(false);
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

            await database.Database.ExecuteSqlRawAsync(
                """
                BEGIN
                  BEGIN
                    EXECUTE IMMEDIATE 'ALTER TABLE MRC_CAMPISCHEMA ADD (CMSC_IS_HEADER NUMBER(1) DEFAULT 0)';
                  EXCEPTION
                    WHEN OTHERS THEN
                      IF SQLCODE != -1430 THEN
                        RAISE;
                      END IF;
                  END;
                  UPDATE MRC_CAMPISCHEMA SET CMSC_IS_HEADER = 0 WHERE CMSC_IS_HEADER IS NULL;
                END;
                """,
                cancellationToken).ConfigureAwait(false);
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
        if (!await database.FormatiDocumento.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in new (int Id, string Label)[] { (1, "CSV"), (2, "CSV TypeRecord"), (3, "TXT FIXED LENGHT"), (4, "TXT TYPE RECORD"), (5, "XML"), (6, "EXCEL TEMPLATE") })
            {
                await InsertLookupAsync(database, "MRC_FORMATIDOCUMENTO", "FDOC", item.Id, item.Label, 1, 0, 0, 0, cancellationToken).ConfigureAwait(false);
            }
        }

        if (!await database.Separatori.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in new (int Id, string Label)[] { (1, ","), (2, ";"), (3, "|"), (4, ".") })
            {
                await InsertLookupAsync(database, "MRC_SEPARATORI", "SEP", item.Id, item.Label, 1, 0, 0, 0, cancellationToken).ConfigureAwait(false);
            }
        }

        if (!await database.TipiCampoSchema.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in new (int Id, string Code)[] { (1, "Numeric"), (2, "String"), (3, "DateTime") })
            {
                await database.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO MRC_TIPICAMPOSCHEMA (TCMS_ID, TCMS_CODE, TCMS_ACTIVE, TCMS_DELETED, TCMS_HIDDEN, TCMS_SYSTEM) VALUES ({item.Id}, {item.Code}, 1, 0, 0, 0)",
                    cancellationToken).ConfigureAwait(false);
            }
        }

        if (!await database.TipiRecord.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in new (int Id, string Label)[] { (1, "RECORD SINGOLO"), (2, "HEADER"), (3, "DETAIL"), (6, "OUTPUT") })
            {
                await InsertLookupAsync(database, "MRC_TIPIRECORD", "TREC", item.Id, item.Label, 1, 0, 0, 0, cancellationToken).ConfigureAwait(false);
            }
        }

        if (!await database.TipiFlusso.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in new (int Id, string Label)[] { (1, "FILE SINGOLO"), (2, "FILES MULTIPLI"), (3, "FILE MULTIPLO CON PREELABORAZIONE"), (4, "FILE SINGOLO A TIPI RECORD ") })
            {
                await database.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO MRC_TIPIFLUSSO (TPFL_ID, TPFL_DESCRIPTION, TPFL_ACTIVE, TPFL_DELETED, TPFL_HIDDEN, TPFL_SYSTEM) VALUES ({item.Id}, {item.Label}, 1, 0, 0, 0)",
                    cancellationToken).ConfigureAwait(false);
            }
        }

        if (!await database.TipiConsegna.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in new (int Id, string Label)[] { (1, "RX"), (2, "TX"), (3, "PO") })
            {
                await InsertLookupAsync(database, "MRC_TIPICONSEGNA", "TCON", item.Id, item.Label, 1, 0, 0, 0, cancellationToken).ConfigureAwait(false);
            }
        }

        if (!await database.TipiTrasferimento.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in new (int Id, string Label, int Deleted, int Hidden)[] { (1, "FTP", 0, 0), (2, "SFTP", 0, 0), (3, "IMAP/POP", 0, 0), (4, "SHARE SMB", 0, 0), (5, "ND", 1, 1) })
            {
                await InsertLookupAsync(database, "MRC_TIPITRASFERIMENTO", "TTRF", item.Id, item.Label, 1, item.Deleted, item.Hidden, 1, cancellationToken).ConfigureAwait(false);
            }
        }

        if (!await database.PassiTest.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in new (int Id, string Code, string Label, string Description)[]
            {
                (1, "STEP1", "Step 1", "Primo step di verifica della configurazione"),
                (2, "STEP2", "Step 2", "Secondo step di verifica della configurazione"),
                (3, "STEP3", "Step 3", "Terzo step di verifica della configurazione"),
            })
            {
                var ok = item.Label + " ok";
                var failed = item.Label + " terminato con errori";
                await database.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO MRC_PASSISTEST (PPST_ID, PPST_CODE, PPST_LABEL, PPST_DESCRIPTION, PPST_RESULT_OK, PPST_RESULT_FAILED, PPST_ACTIVE, PPST_DELETED, PPST_HIDDEN, PPST_SYSTEM) VALUES ({item.Id}, {item.Code}, {item.Label}, {item.Description}, {ok}, {failed}, 1, 0, 0, 0)",
                    cancellationToken).ConfigureAwait(false);
            }
        }

        if (!await database.FormatiData.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in DateFormats)
            {
                await database.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO MRC_FORMATIDATA (FDAT_ID, FDAT_STRFORMATS, FDAT_STRFORMATSC, FDAT_SAMPLE_OUTPUT, FDAT_DESCRIPTION, FDAT_ID_TYPE_VALUE, FDAT_ACTIVE, FDAT_DELETED, FDAT_HIDDEN, FDAT_SYSTEM) VALUES ({item.Id}, {item.Label}, {item.Pattern}, {item.Sample}, {item.Family}, {item.Kind}, 1, 0, 0, 0)",
                    cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static Task InsertLookupAsync(MercurioDbContext database, string table, string prefix, int id, string label, int active, int deleted, int hidden, int system, CancellationToken cancellationToken)
    {
        if (table is not ("MRC_FORMATIDOCUMENTO" or "MRC_SEPARATORI" or "MRC_TIPIRECORD" or "MRC_TIPICONSEGNA" or "MRC_TIPITRASFERIMENTO")
            || prefix is not ("FDOC" or "SEP" or "TREC" or "TCON" or "TTRF"))
        {
            throw new InvalidOperationException("Tabella di lookup non prevista.");
        }

        var sql = "INSERT INTO " + table + " (" + prefix + "_ID, " + prefix + "_DESCRIPTION, " + prefix + "_ACTIVE, " + prefix + "_DELETED, " + prefix + "_HIDDEN, " + prefix + "_SYSTEM) VALUES ({0}, {1}, {2}, {3}, {4}, {5})";
#pragma warning disable EF1002
        return database.Database.ExecuteSqlRawAsync(sql, [id, label, active, deleted, hidden, system], cancellationToken);
#pragma warning restore EF1002
    }

    private static readonly (int Id, string Label, string Pattern, string Sample, string Family, int Kind)[] DateFormats =
    [
        (1, "YYYY-MM-DD", "yyyy-MM-dd", "1998-11-23", "STANDARD ISO", 5),
        (2, "DDMMYYYY", "ddMMyyyy", "24011998", "Italian", 5),
        (3, "DD-MM-YY", "dd-MM-yy", "24-01-98", "Italian", 5),
        (4, "DD-MM-YYYY", "dd-MM-yyyy", "24-01-1998", "Italian", 5),
        (5, "MM/DD/YY", "MM/dd/yy", "11/23/98", "USA", 5),
        (6, "MM/DD/YYYY", "MM/dd/yyyy", "11/23/1998", "USA", 5),
        (7, "YY.MM.DD", "yy.MM.dd", "72:01:01", "ANSI", 5),
        (8, "YYYY.MM.DD", "yyyy.MM.dd", "1972:01:01", "ANSI", 5),
        (9, "DD/MM/YY", "dd/MM/yy", "19/02/1972", "British/French", 5),
        (10, "DD/MM/YYYY", "dd/MM/yyyy", "19/02/1972", "British/French", 5),
        (11, "DD.MM.YY", "dd.MM.yy", "25:12:05", "German", 5),
        (12, "DD.MM.YYYY", "dd.MM.yyyy", "25.12.2005", "German", 5),
        (13, "HH:MM:SS", "HH:mm:ss", "03.01.53", "-", 7),
        (14, "MM-DD-YY", "MM-dd-yy", "01-23-06", "USA", 5),
        (15, "MM-DD-YYYY", "MM-dd-yyyy", "01-23-2006", "USA", 5),
        (16, "YY/MM/DD", "yy/MM/dd", "98/11/23", "-", 5),
        (17, "YYYY/MM/DD", "yyyy/MM/dd", "23/11/1998", "-", 5),
        (18, "YYMMDD", "yyMMdd", "980124", "ISO", 5),
        (19, "YYYYMMDD", "yyyyMMdd", "19980124", "ISO", 5),
        (20, "HH:MI:SS:MMM(24H)", "HH:MI:ss:MMM", "11:34:23:013", "-", 7),
        (21, "YYYY-MM-DD HH:MI:SS(24h)", "yyyy-MM-dd HH:mm:ss", "2018-01-23  13.42.24", "ODBC Canonical", 6),
        (22, "YYYY-MM-DD HH:MI:SS.MMM(24h)", "yyyy-MM-dd HH:mm:ss.fff", "1972-02-19 06:35:24.489", "ODBC Canonical (with milliseconds)", 6),
        (23, "YYYY-MM-DDTHH:MM:SS:MMM", "yyyy-MM-ddtHH:mm:ss:fff", "1998-11-23T11:25:43:250", "ISO8601", 6),
        (24, "YYYY-MM-DD-HH.MM.SS.mmmmmm", "yyyy-MM-dd-HH.mm.ss.ffffff", "2019-01-10-16.14.01.000000", "custom", 6),
        (26, "DDMMYY", "ddMMyy", "150418", "Short", 5),
        (27, "DDMMYYYYHHmmss", "ddMMyyyyHHmmss", "31122020153015", "LONG", 5),
        (28, "DD-MMM-YYYY", "dd-MMM-yyyy", "28-gen-2020", "ITALIAN", 5),
        (29, "YYYYMMDDHHmmss", "yyyyMMddHHmmss", "20200608134224", "ISO", 5),
        (30, "DD/MM/YYYY HH:MM", "dd/MM/yyyy HH:mm", "22/01/2021 16:29", "-", 5),
    ];
}
