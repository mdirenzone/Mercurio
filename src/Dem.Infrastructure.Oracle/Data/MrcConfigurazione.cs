namespace Dem.Infrastructure.Oracle.Data;

public sealed class MrcConfigurazione : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public int Sort { get; set; }

    public string Key { get; set; } = "";

    public string? Description { get; set; }

    public string? Value { get; set; }

    public bool? Password { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}
