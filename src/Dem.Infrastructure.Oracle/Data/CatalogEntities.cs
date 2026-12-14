namespace Dem.Infrastructure.Oracle.Data;

public abstract class MrcLookup : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public string? Description { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcFormatoDocumento : MrcLookup;

public sealed class MrcSeparatore : MrcLookup;

public sealed class MrcTipoRecord : MrcLookup;

public sealed class MrcTipoConsegna : MrcLookup;

public sealed class MrcTipoTrasferimento : MrcLookup;

public sealed class MrcFormatoData : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public string Label { get; set; } = "";

    public string? Pattern { get; set; }

    public string? Sample { get; set; }

    public string? Description { get; set; }

    public int? TypeValueId { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcTipoCampoSchema : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public string Code { get; set; } = "";

    public DateTime? LastUpd { get; set; }

    public int? UserUpdId { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcTipoFlusso : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public string Description { get; set; } = "";

    public string? Note { get; set; }

    public DateTime? LastUpd { get; set; }

    public int? UserUpdId { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcTemplateExcel : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public string? FileRoot { get; set; }

    public string? FileName { get; set; }

    public string? FileNameOut { get; set; }

    public DateTime? LastUpd { get; set; }

    public int? UserUpdId { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcPassoTest : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public string? Code { get; set; }

    public string? Label { get; set; }

    public string? Description { get; set; }

    public string? ResultOk { get; set; }

    public string? ResultFailed { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcSchema : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public string? Description { get; set; }

    public int? DocFormatId { get; set; }

    public int? SeparatorId { get; set; }

    public string? RecordTypeIdentifier { get; set; }

    public bool? HasHeader { get; set; }

    public int? ExcelTemplateId { get; set; }

    public string? Note { get; set; }

    public DateTime? LastUpd { get; set; }

    public int? UserUpdId { get; set; }

    public bool? CsvTerminator { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcCampoSchema : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public int? SchemaId { get; set; }

    public int? Position { get; set; }

    public string? Name { get; set; }

    public string? SourceName { get; set; }

    public int? TypeId { get; set; }

    public int? PosStart { get; set; }

    public int? Length { get; set; }

    public bool? Required { get; set; }

    public int? ThousandSeparatorId { get; set; }

    public int? DecimalSeparatorId { get; set; }

    public int? DateFormatId { get; set; }

    public int? Decimals { get; set; }

    public bool? Skip { get; set; }

    public string? Align { get; set; }

    public bool? Trim { get; set; }

    public double? Factor { get; set; }

    public string? MinusPosition { get; set; }

    public bool? IsKey { get; set; }

    public bool? IsRecordTypeIdentifier { get; set; }

    public string? FixedValue { get; set; }

    public string? Filler { get; set; }

    public string? Note { get; set; }

    public bool? IsHeader { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcOutput : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public string? Description { get; set; }

    public string? Note { get; set; }

    public DateTime? LastUpd { get; set; }

    public int? UserUpdId { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcCampoOutput : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public int? OutputId { get; set; }

    public int? Position { get; set; }

    public string? Name { get; set; }

    public string? FixedValue { get; set; }

    public DateTime? LastUpd { get; set; }

    public int? UserUpdId { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcFlusso : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public string? Description { get; set; }

    public int? FlowTypeId { get; set; }

    public int? CompanyId { get; set; }

    public int? PlantId { get; set; }

    public int? ActorId { get; set; }

    public int? DocTypeId { get; set; }

    public int? DeliveryTypeId { get; set; }

    public string? OracleConnectionString { get; set; }

    public string? Note { get; set; }

    public string? CommonTable { get; set; }

    public int? ProgrType { get; set; }

    public Guid? Guid { get; set; }

    public string? GatewayContext { get; set; }

    public string? CoreContext { get; set; }

    public bool? NotificationMail { get; set; }

    public string? MailTo { get; set; }

    public string? MailCcn { get; set; }

    public string? MailBcn { get; set; }

    public string? MailSubject { get; set; }

    public string? MailBody { get; set; }

    public int? TestStep { get; set; }

    public DateTime? LastUpd { get; set; }

    public int? UserUpdId { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }

    public DateTime? CreationDate { get; set; }

    public int? IndexInsert { get; set; }

    public bool? Scheduled { get; set; }

    public bool? IsTest { get; set; }

    public DateTime? NextRun { get; set; }

    public DateTime? LastRun { get; set; }

    public DateTime? CurrentRun { get; set; }

    public DateTime? MailLastTime { get; set; }

    public bool? NotificationMailKo { get; set; }

    public string? SpHostInfoMaster { get; set; }

    public bool? ManualDelivery { get; set; }
}

public sealed class MrcDatoFlusso : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public int? FlowId { get; set; }

    public int? SchemaId { get; set; }

    public int? OutputId { get; set; }

    public int? Progressive { get; set; }

    public string? Description { get; set; }

    public int? RecordTypeId { get; set; }

    public bool? MultiHeader { get; set; }

    public int? TransferTypeId { get; set; }

    public string? SourceName { get; set; }

    public string? SourcePath { get; set; }

    public string? SourceUsername { get; set; }

    public string? SourcePassword { get; set; }

    public bool? Required { get; set; }

    public string? KeyFile { get; set; }

    public bool? FileUnique { get; set; }

    public int? FileAppend { get; set; }

    public string? FileNameHostProcedure { get; set; }

    public string? TrafficLight { get; set; }

    public bool? RemoveNonCompliant { get; set; }

    public int? ErrorTypeId { get; set; }

    public bool? CheckHost { get; set; }

    public string? CheckHostProcedure { get; set; }

    public int? DestinationTypeId { get; set; }

    public string? HostProcedure { get; set; }

    public string? Destination { get; set; }

    public string? MailTo { get; set; }

    public string? MailCcn { get; set; }

    public string? MailBcn { get; set; }

    public string? MailSubject { get; set; }

    public string? MailBody { get; set; }

    public string? Note { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }

    public bool? LastFieldVariable { get; set; }

    public bool? AcceptEmptyFile { get; set; }

    public int? FileEncode { get; set; }

    public string? SshKey { get; set; }

    public string? MailInfoProcedure { get; set; }

    public bool? Extraction { get; set; }
}

public sealed class MrcOutputFlusso : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public int? FlowId { get; set; }

    public int? FieldId { get; set; }

    public int? Position { get; set; }

    public string? Name { get; set; }

    public string? FixedValue { get; set; }

    public DateTime? LastUpd { get; set; }

    public int? UserUpdId { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcPianificazione : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public int Id { get; set; }

    public int? ItemId { get; set; }

    public string? OwnerSid { get; set; }

    public int? FrequencyType { get; set; }

    public int? Interval { get; set; }

    public int? SubdayType { get; set; }

    public int? SubdayInterval { get; set; }

    public int? RelativeInterval { get; set; }

    public int? RecurrenceFactor { get; set; }

    public int? StartDate { get; set; }

    public int? EndDate { get; set; }

    public int? StartTime { get; set; }

    public int? EndTime { get; set; }

    public DateTime? LastUpd { get; set; }

    public int? UserUpdId { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }

    public DateTime? LastCheck { get; set; }
}

public sealed class MrcDocumentoFlusso : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public string Guid { get; set; } = "";

    public int? FlowId { get; set; }

    public string? FileRoot { get; set; }

    public string? FilePath { get; set; }

    public string? Name { get; set; }

    public string? Extension { get; set; }

    public string? Description { get; set; }

    public string? Note { get; set; }

    public DateTime? UploadedAt { get; set; }

    public bool? Active { get; set; }

    public bool? Deleted { get; set; }

    public bool? Hidden { get; set; }

    public bool? IsSystem { get; set; }
}

public sealed class MrcTestFlusso : IMrcAudit
{
    public DateTime? DataIns { get; set; }

    public string? UserIns { get; set; }

    public string? PcIns { get; set; }

    public DateTime? DataUpd { get; set; }

    public string? UserUpd { get; set; }

    public string? PcUpd { get; set; }

    public long? Seq { get; set; }

    public long Id { get; set; }

    public int? FlowId { get; set; }

    public int? ButtonId { get; set; }

    public int? StatusCode { get; set; }

    public int? Status { get; set; }

    public DateTime? LastUpd { get; set; }

    public int? UserUpdId { get; set; }
}
