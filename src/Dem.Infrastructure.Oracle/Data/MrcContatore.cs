namespace Dem.Infrastructure.Oracle.Data;

public sealed class MrcContatore : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public int PlantId { get; set; }

    public int ActorId { get; set; }

    public int DocTypeId { get; set; }

    public int Progressive { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}
