namespace Dem.Anagrafiche.Catalog;

public sealed record LookupItem(int Id, string Label, bool Hidden = false);

public sealed record DateFormatItem(int Id, string Label, string? Pattern, string? Sample);

public sealed record PartyItem(int Id, int? CompanyId, string Code, string Label);

public sealed record CatalogLookups(
    IReadOnlyList<LookupItem> DocFormats,
    IReadOnlyList<LookupItem> Separators,
    IReadOnlyList<LookupItem> FieldSeparators,
    IReadOnlyList<DateFormatItem> DateFormats,
    IReadOnlyList<LookupItem> FieldTypes,
    IReadOnlyList<LookupItem> RecordTypes,
    IReadOnlyList<LookupItem> FlowTypes,
    IReadOnlyList<LookupItem> DeliveryTypes,
    IReadOnlyList<LookupItem> TransferTypes,
    IReadOnlyList<LookupItem> ExcelTemplates,
    IReadOnlyList<LookupItem> ErrorTypes,
    IReadOnlyList<LookupItem> FileAppendModes,
    IReadOnlyList<LookupItem> FileEncodings,
    IReadOnlyList<LookupItem> ScheduleTypes,
    IReadOnlyList<LookupItem> SubdayTypes,
    IReadOnlyList<LookupItem> MonthlyDayCodes,
    IReadOnlyList<PartyItem> Companies,
    IReadOnlyList<PartyItem> Plants,
    IReadOnlyList<PartyItem> Actors,
    IReadOnlyList<PartyItem> DocTypes,
    IReadOnlyList<LookupItem> TestSteps);

public sealed record SchemaFieldModel(
    int? Id,
    int Position,
    string? SourceName,
    string? Name,
    int? TypeId,
    int? PosStart,
    int? Length,
    bool Required,
    bool Skip,
    bool Trim,
    bool IsKey,
    bool IsRecordTypeIdentifier,
    string? Align,
    string? MinusPosition,
    int? ThousandSeparatorId,
    int? DecimalSeparatorId,
    int? Decimals,
    double? Factor,
    int? DateFormatId,
    string? FixedValue,
    string? Filler,
    string? Note,
    bool IsHeader = false);

public sealed record SchemaModel(
    int Id,
    string? Description,
    int? DocFormatId,
    string? DocFormat,
    bool CsvTerminator,
    int? SeparatorId,
    string? Separator,
    bool HasHeader,
    string? RecordTypeIdentifier,
    int? ExcelTemplateId,
    string? ExcelTemplate,
    string? Note,
    int Fields,
    DateTime? LastUpdate,
    bool Active,
    IReadOnlyList<SchemaFieldModel>? FieldRows,
    IReadOnlyList<SchemaFieldModel>? HeaderFieldRows = null);

public sealed record SaveSchema(
    string? Description,
    int? DocFormatId,
    bool CsvTerminator,
    int? SeparatorId,
    bool HasHeader,
    string? RecordTypeIdentifier,
    int? ExcelTemplateId,
    string? Note,
    bool Active,
    bool DisableUsingFlows,
    IReadOnlyList<SchemaFieldModel>? Fields,
    IReadOnlyList<SchemaFieldModel>? HeaderFields = null);

public sealed record OutputFieldModel(
    int? Id,
    int Position,
    string? Name,
    string? FixedValue);

public sealed record OutputUsage(int FlowId, string? Flow, int FlowDataId, string? FlowData);

public sealed record OutputModel(
    int Id,
    string? Description,
    string? Note,
    int Fields,
    DateTime? LastUpdate,
    bool Active,
    IReadOnlyList<OutputFieldModel>? FieldRows,
    IReadOnlyList<OutputUsage>? Usages);

public sealed record SaveOutput(
    string? Description,
    string? Note,
    bool Active,
    IReadOnlyList<OutputFieldModel>? Fields);

public sealed record ScheduleForm(
    int Occurs,
    int RecursEvery,
    bool Monday,
    bool Tuesday,
    bool Wednesday,
    bool Thursday,
    bool Friday,
    bool Saturday,
    bool Sunday,
    string MonthlyKind,
    int DayNumber,
    int MonthNumber,
    int TheInterval,
    int TheDay,
    bool Once,
    string? OnceAt,
    string? StartingAt,
    string? EndingAt,
    int? SubdayType,
    int? SubdayInterval,
    string? StartDate,
    string? EndDate,
    bool NoEndDate);

public sealed record FlowDataModel(
    int? Id,
    string? Description,
    int? SchemaId,
    string? Schema,
    int? OutputId,
    string? Output,
    int? Progressive,
    int? RecordTypeId,
    bool MultiHeader,
    int? TransferTypeId,
    string? SourceName,
    string? SourcePath,
    string? SourceUsername,
    bool HasPassword,
    string? Password,
    bool ClearPassword,
    bool Required,
    string? KeyFile,
    bool FileUnique,
    int? FileAppend,
    string? TrafficLight,
    bool RemoveNonCompliant,
    int? ErrorTypeId,
    bool CheckHost,
    string? CheckHostProcedure,
    string? HostProcedure,
    string? MailInfoProcedure,
    string? Destination,
    string? MailTo,
    string? MailCcn,
    string? MailBcn,
    string? MailSubject,
    string? MailBody,
    string? Note,
    bool LastFieldVariable,
    bool AcceptEmptyFile,
    int? FileEncode,
    int? CopyPasswordFromId = null,
    bool Extraction = false);

public sealed record FlowListItem(
    int Id,
    bool Active,
    bool Scheduled,
    bool IsTest,
    string Delivery,
    string? PlantCode,
    string? ActorCode,
    string? ActorDescription,
    string? DocType,
    string? Description,
    DateTime? LastUpdate,
    string? FlowType,
    string? PlantDescription,
    string? CompanyCode,
    string? CompanyDescription,
    string Guid,
    bool HasOracleConnectionString,
    string? SpHostInfoMaster,
    DateTime? NextRun,
    DateTime? LastRun,
    DateTime? CurrentRun,
    string? Note,
    bool ManualDelivery);

public sealed record FlowModel(
    int Id,
    string? Description,
    int FlowTypeId,
    int CompanyId,
    int PlantId,
    int ActorId,
    int DocTypeId,
    int DeliveryTypeId,
    bool HasOracleConnectionString,
    string? SpHostInfoMaster,
    string? Note,
    bool Scheduled,
    bool ManualDelivery,
    bool NotificationMail,
    bool NotificationMailKo,
    string? MailTo,
    string? MailCcn,
    string? MailBcn,
    string? MailSubject,
    string? MailBody,
    bool Active,
    bool IsTest,
    int TestStep,
    string Guid,
    DateTime? LastUpdate,
    DateTime? CreationDate,
    DateTime? NextRun,
    DateTime? LastRun,
    DateTime? CurrentRun,
    ScheduleForm? Schedule,
    IReadOnlyList<FlowDataModel> FlowData);

public sealed record SaveFlow(
    string? Description,
    int? FlowTypeId,
    int? CompanyId,
    int? PlantId,
    int? ActorId,
    int? DocTypeId,
    int? DeliveryTypeId,
    string? OracleConnectionString,
    bool ClearOracleConnectionString,
    string? SpHostInfoMaster,
    string? Note,
    bool Scheduled,
    bool ManualDelivery,
    bool NotificationMail,
    bool NotificationMailKo,
    string? MailTo,
    string? MailCcn,
    string? MailBcn,
    string? MailSubject,
    string? MailBody,
    bool Active,
    bool IsTest,
    ScheduleForm? Schedule,
    IReadOnlyList<FlowDataModel>? FlowData,
    DateTime? ExpectedLastUpdate = null);

public sealed record CloneFlow(int? CompanyId, int? PlantId, int? ActorId, int? DocTypeId);

public sealed record MappingRow(
    int? FlowOutputId,
    int? SchemaFieldId,
    int? OutputFieldId,
    int Position,
    int? PositionOld,
    bool Skip,
    string State,
    string? OutputName,
    string? FixedValue,
    string? Type,
    string? NameField,
    string? SourceName,
    bool Required,
    bool FieldSkip,
    bool Trim,
    bool IsKey,
    bool IsRecordTypeIdentifier,
    string? Align,
    string? MinusPosition,
    double? Factor,
    string? Filler);

public sealed record MappingSchemaField(
    int Id,
    int Position,
    string? SourceName,
    string? Name,
    string? Type,
    bool Required,
    bool Skip,
    bool IsKey,
    bool IsRecordTypeIdentifier,
    bool Used);

public sealed record MappingFlowOutput(
    int Id,
    int SchemaFieldId,
    int Position,
    string? OutputName,
    string? FixedValue,
    string? Type,
    string? NameField,
    bool Required,
    bool FieldSkip,
    bool Trim,
    bool IsKey,
    bool IsRecordTypeIdentifier,
    string? Align,
    string? MinusPosition,
    double? Factor,
    string? Filler);

public sealed record MappingView(
    int FlowDataId,
    string? FlowData,
    int? SchemaId,
    string? Schema,
    int? OutputId,
    string? Output,
    int SchemaFields,
    IReadOnlyList<MappingRow> Rows,
    IReadOnlyList<MappingSchemaField> Fields,
    IReadOnlyList<MappingFlowOutput> FlowOutputs);

public sealed record ReorderMapping(IReadOnlyList<int>? Ids);

public sealed record SaveMappingRow(
    int? FlowOutputId,
    int SchemaFieldId,
    int Position,
    string? OutputName,
    string? FixedValue);

public sealed record FlowDocumentItem(
    string Guid,
    string? Name,
    string? Description,
    string? Note,
    DateTime? UploadedAt);

public sealed record SaveFlowDocument(string? Description, string? Note);

public sealed record FlowTestResult(int ButtonId, string Label, bool Ok, string Message);

public sealed record FlowConnectionTest(int? FlowId, int? PlantId, string? ConnectionString);

public sealed record FlowConnectionProbe(bool Reachable, string Message);

public sealed record FlowHostProcedures(bool Reachable, string Message, IReadOnlyList<string> Names);

public sealed record FilePreview(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows, string Message);

public sealed record ProposedFields(IReadOnlyList<SchemaFieldModel> Fields, string Message);

public sealed record NumberPreview(string Positive, string Negative);

public sealed record ExcelTemplateModel(int Id, string? FileNameOut, DateTime? LastUpdate);

public sealed record RenameExcelTemplate(string? FileNameOut);
