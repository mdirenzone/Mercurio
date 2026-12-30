namespace Dem.Infrastructure.Oracle.Data;

public sealed class MrcJsonContratto : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    /// <summary>Revisione: aumenta a ogni modifica e fa fallire chi salva partendo da dati superati.</summary>
    public long? Seq { get; set; }

    public int Id { get; set; }

    public string Name { get; set; } = "";

    public string? Version { get; set; }

    public byte[] Document { get; set; } = [];

    public string Fingerprint { get; set; } = "";

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcJsonProfilo : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    /// <summary>Revisione: aumenta a ogni modifica e fa fallire chi salva partendo da dati superati.</summary>
    public long? Seq { get; set; }

    public int Id { get; set; }

    public string Name { get; set; } = "";

    public int DeliveryTypeId { get; set; }

    public int? SchemaId { get; set; }

    public string? Note { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcJsonVersione : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    /// <summary>Revisione: aumenta a ogni modifica e fa fallire chi salva partendo da dati superati.</summary>
    public long? Seq { get; set; }

    public int Id { get; set; }

    public int ProfileId { get; set; }

    public int Version { get; set; }

    public string Status { get; set; } = "";

    public byte[] Document { get; set; } = [];

    public string Fingerprint { get; set; } = "";

    public int? ContractId { get; set; }

    public string? ContractSchema { get; set; }

    public string? Note { get; set; }

    public DateTime? ActivatedAt { get; set; }

    public string? ActivatedBy { get; set; }
}
