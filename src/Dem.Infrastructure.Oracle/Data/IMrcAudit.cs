namespace Dem.Infrastructure.Oracle.Data;

public interface IMrcAudit
{
    DateTime? DataIns { get; set; }

    string? UserIns { get; set; }

    string? PcIns { get; set; }

    DateTime? DataUpd { get; set; }

    string? UserUpd { get; set; }

    string? PcUpd { get; set; }

    long? Seq { get; set; }
}
