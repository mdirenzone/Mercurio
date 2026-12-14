using System.Globalization;
using System.Text;

namespace Dem.Anagrafiche.Catalog;

public static class CatalogRules
{
    public const int DeliveryRx = 1;
    public const int DeliveryTx = 2;
    public const int TransferNd = 5;
    public const int FormatCsv = 1;
    public const int FormatCsvTypeRecord = 2;
    public const int FormatFixed = 3;
    public const int FormatTextTypeRecord = 4;
    public const int FormatXml = 5;
    public const int FormatExcel = 6;
    public const int TypeNumeric = 1;
    public const int TypeString = 2;
    public const int TypeDate = 3;
    public const int ChannelMail = 3;

    public static bool SeparatorEnabled(int? formatId) => formatId is FormatCsv or FormatCsvTypeRecord;

    public static bool ExcelEnabled(int? formatId) => formatId == FormatExcel;

    public static bool ExcelExtractionSchema(int? formatId, int? templateId) =>
        formatId == FormatExcel && templateId is > 0;

    public static bool PositionsRequired(int? formatId) => formatId is FormatFixed or FormatTextTypeRecord;

    public static int? ChannelOf(int? deliveryTypeId, int? transferTypeId, int? shownOnDestination) =>
        deliveryTypeId == DeliveryTx ? shownOnDestination : transferTypeId;

    public static int? OutputIdOf(int? deliveryTypeId, int? outputId)
    {
        if (deliveryTypeId != DeliveryRx || outputId is null or 0)
        {
            return null;
        }

        return outputId;
    }

    public static string MappingState(bool skip, int position, int? positionOld)
    {
        if (skip || positionOld is null)
        {
            return "missing";
        }

        return positionOld.Value == position ? "same" : "moved";
    }

    public static ScheduleStored EncodeSchedule(ScheduleForm form)
    {
        var occurs = form.Occurs is 8 or 16 ? form.Occurs : 4;
        var once = form.Once || form.SubdayType is null or 1;
        var start = ParseDate(form.StartDate) ?? int.Parse(DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        var end = form.NoEndDate ? 99991231 : ParseDate(form.EndDate) ?? 99991231;
        var onceTime = ParseTime(form.OnceAt) ?? 0;
        var startTime = once ? onceTime : ParseTime(form.StartingAt) ?? 0;
        var endTime = once ? 0 : ParseTime(form.EndingAt) ?? 0;
        var subdayType = once ? 1 : form.SubdayType is 8 or 4 or 2 ? form.SubdayType.Value : 8;
        var subdayInterval = once ? 0 : Math.Max(form.SubdayInterval ?? 1, 0);
        int interval;
        int factor;
        var relative = 0;
        if (occurs == 8)
        {
            interval = WeekMask(form);
            factor = Math.Max(form.RecursEvery, 1);
        }
        else if (occurs == 16)
        {
            if (string.Equals(form.MonthlyKind, "the", StringComparison.OrdinalIgnoreCase))
            {
                interval = form.TheDay is 0 ? 8 : form.TheDay;
                relative = form.TheInterval is 0 ? 1 : form.TheInterval;
            }
            else
            {
                interval = Math.Max(form.DayNumber, 1);
            }

            factor = Math.Max(form.MonthNumber, 1);
        }
        else
        {
            interval = Math.Max(form.RecursEvery, 1);
            factor = 0;
        }

        return new ScheduleStored(occurs, interval, subdayType, subdayInterval, relative, factor, start, end, startTime, endTime);
    }

    public static ScheduleForm DecodeSchedule(
        int occurs,
        int interval,
        int subdayType,
        int subdayInterval,
        int relative,
        int factor,
        int startDate,
        int endDate,
        int startTime,
        int endTime)
    {
        var weekly = occurs == 8;
        var monthly = occurs == 16;
        var once = subdayType == 1;
        return new ScheduleForm(
            occurs is 8 or 16 ? occurs : 4,
            weekly || !monthly ? (weekly ? Math.Max(factor, 1) : Math.Max(interval, 1)) : 1,
            weekly && (interval & 2) == 2,
            weekly && (interval & 4) == 4,
            weekly && (interval & 8) == 8,
            weekly && (interval & 16) == 16,
            weekly && (interval & 32) == 32,
            weekly && (interval & 64) == 64,
            weekly && (interval & 1) == 1,
            monthly && relative != 0 ? "the" : "day",
            monthly && relative == 0 ? interval : 1,
            monthly ? Math.Max(factor, 1) : 1,
            relative == 0 ? 1 : relative,
            monthly && relative != 0 ? interval : 8,
            once,
            once ? FormatTime(startTime) : null,
            once ? null : FormatTime(startTime),
            once ? null : FormatTime(endTime == 0 ? startTime : endTime),
            once ? null : subdayType,
            once ? null : subdayInterval,
            FormatDate(startDate),
            endDate == 99991231 ? null : FormatDate(endDate),
            endDate == 99991231);
    }

    public static NumberPreview FormatNumber(
        string? raw,
        int? decimals,
        string? thousand,
        string? decimalSeparator,
        string? minusPosition,
        double? factor)
    {
        var value = ParseNumber(raw, thousand, decimalSeparator);
        if (factor is > 0 and not 1)
        {
            value *= factor.Value;
        }

        var places = Math.Max(decimals ?? 0, 0);
        var positive = Format(value, places, thousand, decimalSeparator);
        var negativeBody = Format(Math.Abs(value), places, thousand, decimalSeparator);
        var negative = string.Equals(minusPosition, "R", StringComparison.OrdinalIgnoreCase)
            ? negativeBody + "-"
            : string.Equals(minusPosition, "L", StringComparison.OrdinalIgnoreCase)
                ? "- " + negativeBody
                : "-" + negativeBody;
        return new NumberPreview(positive, negative);
    }

    public static FilePreview PreviewFile(
        byte[] content,
        int? formatId,
        string? separator,
        bool hasHeader,
        IReadOnlyList<SchemaFieldModel>? fields)
    {
        var lines = ReadLines(content);
        if (lines.Count == 0)
        {
            return new FilePreview([], [], "Il file è vuoto.");
        }

        if (SeparatorEnabled(formatId) || (!PositionsRequired(formatId) && separator is not null))
        {
            var sep = string.IsNullOrEmpty(separator) ? ";" : separator;
            var table = lines.Select(line => Split(line, sep)).ToList();
            var width = table.Max(row => row.Count);
            IReadOnlyList<string> columns;
            var data = table;
            if (hasHeader && table.Count > 0)
            {
                columns = table[0].Select((name, index) => string.IsNullOrWhiteSpace(name) ? "COL" + (index + 1) : name).ToArray();
                data = table.Skip(1).ToList();
            }
            else
            {
                columns = Enumerable.Range(1, width).Select(index => "COL" + index).ToArray();
            }

            return new FilePreview(columns, data.Take(20).Select(row => (IReadOnlyList<string>)row).ToArray(), "Anteprima delle prime righe. Nessun dato è stato scritto.");
        }

        var slices = (fields ?? [])
            .Where(field => field.PosStart is > 0 && field.Length is > 0)
            .OrderBy(field => field.Position)
            .ToList();
        if (slices.Count == 0)
        {
            return new FilePreview(["Riga"], lines.Take(20).Select(line => (IReadOnlyList<string>)[line]).ToArray(), "Nessuna posizione è valorizzata: la riga è mostrata intera.");
        }

        var names = slices.Select(field => string.IsNullOrWhiteSpace(field.SourceName) ? field.Name ?? ("Campo " + field.Position) : field.SourceName!).ToArray();
        var rows = lines.Take(20).Select(line => (IReadOnlyList<string>)slices.Select(field => Slice(line, field.PosStart!.Value, field.Length!.Value)).ToArray()).ToArray();
        return new FilePreview(names, rows, "Anteprima a posizioni. Nessun dato è stato scritto.");
    }

    public static ProposedFields ProposeFields(byte[] content, int? formatId, string? separator, bool hasHeader)
    {
        var lines = ReadLines(content);
        if (lines.Count == 0)
        {
            return new ProposedFields([], "Il file non contiene righe.");
        }

        var header = Split(lines[0], string.IsNullOrEmpty(separator) ? ";" : separator);
        if (IsConfiguration(header))
        {
            return new ProposedFields(ReadConfiguration(lines, separator), "Campi letti dal file di configurazione. Non sono ancora salvati.");
        }

        if (!SeparatorEnabled(formatId) && formatId is not null)
        {
            return new ProposedFields([], "Per un tracciato a posizioni serve un file di configurazione con le colonne Name, Type, Position, Length.");
        }

        var names = hasHeader
            ? header.ToArray()
            : Enumerable.Range(1, header.Count).Select(index => "COL" + index).ToArray();
        var fields = names.Select((name, index) => new SchemaFieldModel(
            null,
            index + 1,
            string.IsNullOrWhiteSpace(name) ? "COL" + (index + 1) : name,
            string.IsNullOrWhiteSpace(name) ? "COL" + (index + 1) : name,
            TypeString,
            null,
            null,
            false,
            false,
            true,
            false,
            false,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null)).ToArray();
        return new ProposedFields(fields, "Campi proposti dalle colonne del file. Non sono ancora salvati.");
    }

    public static string? DateSample(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return null;
        }

        var sample = new DateTime(1998, 1, 24, 11, 34, 23, 13);
        try
        {
            return sample.ToString(pattern, CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public static int WeekMask(ScheduleForm form)
    {
        var mask = 0;
        if (form.Sunday) mask |= 1;
        if (form.Monday) mask |= 2;
        if (form.Tuesday) mask |= 4;
        if (form.Wednesday) mask |= 8;
        if (form.Thursday) mask |= 16;
        if (form.Friday) mask |= 32;
        if (form.Saturday) mask |= 64;
        return mask;
    }

    private static List<SchemaFieldModel> ReadConfiguration(List<string> lines, string? separator)
    {
        var sep = string.IsNullOrEmpty(separator) ? ";" : separator;
        var header = Split(lines[0], sep).Select(cell => cell.Trim()).ToArray();
        int Index(params string[] names)
        {
            for (var i = 0; i < header.Length; i++)
            {
                if (names.Any(name => string.Equals(header[i], name, StringComparison.OrdinalIgnoreCase)))
                {
                    return i;
                }
            }

            return -1;
        }

        var name = Index("name", "name field", "namefield");
        var source = Index("source", "source name", "sourcename");
        var type = Index("type", "type value");
        var position = Index("position");
        var posStart = Index("posstart", "pos. start", "pos start");
        var length = Index("length");
        var decimals = Index("decimals");
        var fields = new List<SchemaFieldModel>();
        var ordinal = 1;
        foreach (var line in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var cells = Split(line, sep);
            string? Cell(int index) => index >= 0 && index < cells.Count ? cells[index] : null;
            var typeId = ParseType(Cell(type));
            fields.Add(new SchemaFieldModel(
                null,
                int.TryParse(Cell(position), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedPosition) ? parsedPosition : ordinal,
                Cell(source) ?? Cell(name),
                Cell(name) ?? Cell(source),
                typeId,
                int.TryParse(Cell(posStart), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedStart) ? parsedStart : null,
                int.TryParse(Cell(length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedLength) ? parsedLength : null,
                false,
                false,
                typeId != TypeDate,
                false,
                false,
                null,
                null,
                null,
                null,
                int.TryParse(Cell(decimals), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedDecimals) ? parsedDecimals : null,
                null,
                null,
                null,
                null,
                null));
            ordinal++;
        }

        return fields;
    }

    private static bool IsConfiguration(IReadOnlyList<string> header)
    {
        var folded = header.Select(cell => cell.Trim().ToLowerInvariant()).ToArray();
        return folded.Contains("name") && (folded.Contains("type") || folded.Contains("position") || folded.Contains("length"));
    }

    private static int ParseType(string? value)
    {
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) && id is TypeNumeric or TypeString or TypeDate)
        {
            return id;
        }

        if (string.Equals(value, "Numeric", StringComparison.OrdinalIgnoreCase)) return TypeNumeric;
        if (string.Equals(value, "DateTime", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "Date", StringComparison.OrdinalIgnoreCase)) return TypeDate;
        return TypeString;
    }

    private static double ParseNumber(string? raw, string? thousand, string? decimalSeparator)
    {
        var text = string.IsNullOrWhiteSpace(raw) ? "0" : raw.Trim();
        if (!string.IsNullOrEmpty(thousand) && thousand == decimalSeparator)
        {
            text = text.Replace(thousand, "", StringComparison.Ordinal);
        }
        else
        {
            if (!string.IsNullOrEmpty(thousand))
            {
                text = text.Replace(thousand, "", StringComparison.Ordinal);
            }

            if (!string.IsNullOrEmpty(decimalSeparator) && decimalSeparator != ".")
            {
                text = text.Replace(decimalSeparator, ".", StringComparison.Ordinal);
            }
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    private static string Format(double value, int decimals, string? thousand, string? decimalSeparator)
    {
        var rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
        var pattern = "0." + new string('0', decimals);
        var text = Math.Abs(rounded).ToString(pattern, CultureInfo.InvariantCulture);
        var parts = text.Split('.');
        var whole = parts[0];
        if (!string.IsNullOrEmpty(thousand))
        {
            var groups = new StringBuilder();
            for (var index = 0; index < whole.Length; index++)
            {
                if (index > 0 && (whole.Length - index) % 3 == 0)
                {
                    groups.Append(thousand);
                }

                groups.Append(whole[index]);
            }

            whole = groups.ToString();
        }

        if (decimals == 0)
        {
            return whole;
        }

        return whole + (string.IsNullOrEmpty(decimalSeparator) ? "." : decimalSeparator) + parts[1];
    }

    private static List<string> ReadLines(byte[] content)
    {
        var text = Encoding.UTF8.GetString(content);
        if (text.Contains('\uFFFD', StringComparison.Ordinal))
        {
            text = Encoding.Latin1.GetString(content);
        }

        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n').Where(line => line.Length > 0).ToList();
    }

    private static List<string> Split(string line, string separator)
    {
        if (separator == "|")
        {
            return line.Split('|').ToList();
        }

        return line.Split(separator).ToList();
    }

    private static string Slice(string line, int posStart, int length)
    {
        var start = Math.Max(posStart - 1, 0);
        if (start >= line.Length)
        {
            return "";
        }

        return line.Substring(start, Math.Min(length, line.Length - start));
    }

    public static int? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            || DateTime.TryParse(value, new CultureInfo("it-IT"), DateTimeStyles.None, out parsed))
        {
            return int.Parse(parsed.ToString("yyyyMMdd", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        return null;
    }

    public static int? ParseTime(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var parts = value.Split(':');
        if (parts.Length < 2
            || !int.TryParse(parts[0], out var hour)
            || !int.TryParse(parts[1], out var minute))
        {
            return null;
        }

        var second = parts.Length > 2 && int.TryParse(parts[2], out var parsed) ? parsed : 0;
        return (hour * 10000) + (minute * 100) + second;
    }

    public static string FormatTime(int hhmmss)
    {
        var text = hhmmss.ToString(CultureInfo.InvariantCulture).PadLeft(6, '0');
        return text[..2] + ":" + text[2..4] + ":" + text[4..];
    }

    public static string? FormatDate(int yyyymmdd)
    {
        var text = yyyymmdd.ToString(CultureInfo.InvariantCulture);
        if (text.Length != 8)
        {
            return null;
        }

        return text[..4] + "-" + text[4..6] + "-" + text[6..];
    }
}

public sealed record ScheduleStored(
    int FrequencyType,
    int Interval,
    int SubdayType,
    int SubdayInterval,
    int RelativeInterval,
    int RecurrenceFactor,
    int StartDate,
    int EndDate,
    int StartTime,
    int EndTime);
