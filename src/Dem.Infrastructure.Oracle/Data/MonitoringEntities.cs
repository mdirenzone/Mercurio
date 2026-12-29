namespace Dem.Infrastructure.Oracle.Data;

// Copia locale dei dati della console online. Le righe le scrive solo il processo di copia:
// qui sono entità senza chiave, che EF Core non sa inserire, modificare o eliminare.
// Le colonne di audit e i percorsi dei file non sono mappati perché la tab non li usa.

public sealed class MrcTrasmissione
{
    public long Id { get; set; }

    public int? IdDeliveryType { get; set; }

    public int? IdFlow { get; set; }

    public DateTime? DateReception { get; set; }

    public DateTime? DateProcess { get; set; }

    public int? IdPlant { get; set; }

    public int? IdActor { get; set; }

    public string? DocKey { get; set; }

    public string? DocInfoMaster { get; set; }

    public int Status { get; set; }

    public int? EventType { get; set; }

    public string? ErrorTypeHost { get; set; }
}

public sealed class MrcDatoTrasmissione
{
    public long Id { get; set; }

    public long? IdTrans { get; set; }

    public int? IdFlowData { get; set; }

    public string? FileName { get; set; }
}

public sealed class MrcLogEvento
{
    public long Id { get; set; }

    public long IdRef { get; set; }

    public int EventType { get; set; }

    public int? EventSource { get; set; }

    public string? EventSourceDetail { get; set; }

    public string? EventDescription { get; set; }

    public int? EventResultCode { get; set; }

    public DateTime? EventDate { get; set; }

    public int? ErrorCode { get; set; }

    public int IdUser { get; set; }
}

public sealed class MrcScartoHost
{
    public long IdRow { get; set; }

    public long IdTrans { get; set; }

    public DateTime? DateIns { get; set; }

    public string? Text { get; set; }

    public int? Status { get; set; }

    public string? Log { get; set; }
}

public sealed class MrcTipoEvento
{
    public int Code { get; set; }

    public string? Description { get; set; }
}

public sealed class MrcSorgenteEvento
{
    public int Code { get; set; }

    public string? Description { get; set; }
}

public sealed class MrcCodiceErrore
{
    public int Code { get; set; }

    public string? Description { get; set; }
}

public sealed class MrcCodiceStatoTrasmissione
{
    public int Id { get; set; }

    public string StatusCode { get; set; } = "";

    public string Description { get; set; } = "";
}

public sealed class MrcMonCompagnia
{
    public int Id { get; set; }

    public string Code { get; set; } = "";

    public string Description { get; set; } = "";
}

public sealed class MrcMonStabilimento
{
    public int Id { get; set; }

    public string Code { get; set; } = "";

    public string Description { get; set; } = "";

    public int? IdCompany { get; set; }
}

public sealed class MrcMonAttore
{
    public int Id { get; set; }

    public Guid? Guid { get; set; }

    public string Code { get; set; } = "";

    public string Description { get; set; } = "";
}

public sealed class MrcMonTipoDocumento
{
    public int Id { get; set; }

    public string Description { get; set; } = "";
}

public sealed class MrcMonFlusso
{
    public int Id { get; set; }

    public Guid? Guid { get; set; }

    public string? Description { get; set; }

    public int IdCompany { get; set; }

    public int IdPlant { get; set; }

    public int IdActor { get; set; }

    public int IdDocType { get; set; }

    public int IdDeliveryType { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }
}

public sealed class MrcMonDatoFlusso
{
    public int Id { get; set; }

    public string? Description { get; set; }
}

public sealed class MrcSincronizzazione
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public DateTime? LastOk { get; set; }
}
