using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dem.Infrastructure.Oracle.Data;

public partial class MercurioDbContext
{
    public DbSet<MrcSchema> Schemi => Set<MrcSchema>();

    public DbSet<MrcCampoSchema> CampiSchema => Set<MrcCampoSchema>();

    public DbSet<MrcOutput> Output => Set<MrcOutput>();

    public DbSet<MrcCampoOutput> CampiOutput => Set<MrcCampoOutput>();

    public DbSet<MrcFlusso> Flussi => Set<MrcFlusso>();

    public DbSet<MrcDatoFlusso> DatiFlusso => Set<MrcDatoFlusso>();

    public DbSet<MrcOutputFlusso> OutputFlusso => Set<MrcOutputFlusso>();

    public DbSet<MrcPianificazione> Pianificazioni => Set<MrcPianificazione>();

    public DbSet<MrcDocumentoFlusso> DocumentiFlusso => Set<MrcDocumentoFlusso>();

    public DbSet<MrcTestFlusso> TestFlusso => Set<MrcTestFlusso>();

    public DbSet<MrcContatore> Contatori => Set<MrcContatore>();

    public DbSet<MrcConfigurazione> Configurazioni => Set<MrcConfigurazione>();

    public DbSet<MrcFormatoDocumento> FormatiDocumento => Set<MrcFormatoDocumento>();

    public DbSet<MrcSeparatore> Separatori => Set<MrcSeparatore>();

    public DbSet<MrcFormatoData> FormatiData => Set<MrcFormatoData>();

    public DbSet<MrcTipoCampoSchema> TipiCampoSchema => Set<MrcTipoCampoSchema>();

    public DbSet<MrcTipoRecord> TipiRecord => Set<MrcTipoRecord>();

    public DbSet<MrcTipoFlusso> TipiFlusso => Set<MrcTipoFlusso>();

    public DbSet<MrcTipoConsegna> TipiConsegna => Set<MrcTipoConsegna>();

    public DbSet<MrcTipoTrasferimento> TipiTrasferimento => Set<MrcTipoTrasferimento>();

    public DbSet<MrcTemplateExcel> TemplateExcel => Set<MrcTemplateExcel>();

    public DbSet<MrcPassoTest> PassiTest => Set<MrcPassoTest>();

    private void MapCatalogTables(ModelBuilder modelBuilder)
    {
        MapLookup(modelBuilder.Entity<MrcFormatoDocumento>(), "MRC_FORMATIDOCUMENTO", "FDOC_");
        MapLookup(modelBuilder.Entity<MrcSeparatore>(), "MRC_SEPARATORI", "SEP_");
        MapLookup(modelBuilder.Entity<MrcTipoRecord>(), "MRC_TIPIRECORD", "TREC_");
        MapLookup(modelBuilder.Entity<MrcTipoConsegna>(), "MRC_TIPICONSEGNA", "TCON_");
        MapLookup(modelBuilder.Entity<MrcTipoTrasferimento>(), "MRC_TIPITRASFERIMENTO", "TTRF_");

        modelBuilder.Entity<MrcFormatoData>(entity =>
        {
            entity.ToTable("MRC_FORMATIDATA");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "FDAT_");
            entity.Property(e => e.Id).HasColumnName("FDAT_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Label).HasColumnName("FDAT_STRFORMATS").IsRequired().HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.Pattern).HasColumnName("FDAT_STRFORMATSC").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.Sample).HasColumnName("FDAT_SAMPLE_OUTPUT").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.Description).HasColumnName("FDAT_DESCRIPTION").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.TypeValueId).HasColumnName("FDAT_ID_TYPE_VALUE").HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "FDAT_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcTipoCampoSchema>(entity =>
        {
            entity.ToTable("MRC_TIPICAMPOSCHEMA");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "TCMS_");
            entity.Property(e => e.Id).HasColumnName("TCMS_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Code).HasColumnName("TCMS_CODE").IsRequired().HasMaxLength(40).HasColumnType("VARCHAR2(40 BYTE)");
            entity.Property(e => e.LastUpd).HasColumnName("TCMS_LAST_UPD").HasColumnType("DATE");
            entity.Property(e => e.UserUpdId).HasColumnName("TCMS_USER_UPD").HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "TCMS_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcTipoFlusso>(entity =>
        {
            entity.ToTable("MRC_TIPIFLUSSO");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "TPFL_");
            entity.Property(e => e.Id).HasColumnName("TPFL_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Description).HasColumnName("TPFL_DESCRIPTION").IsRequired().HasMaxLength(1020).HasColumnType("VARCHAR2(1020 BYTE)");
            entity.Property(e => e.Note).HasColumnName("TPFL_NOTE").HasMaxLength(1020).HasColumnType("VARCHAR2(1020 BYTE)");
            entity.Property(e => e.LastUpd).HasColumnName("TPFL_LAST_UPD").HasColumnType("DATE");
            entity.Property(e => e.UserUpdId).HasColumnName("TPFL_USER_UPD").HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "TPFL_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcTemplateExcel>(entity =>
        {
            entity.ToTable("MRC_TEMPLATEEXCEL");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "TEXC_");
            entity.Property(e => e.Id).HasColumnName("TEXC_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.FileRoot).HasColumnName("TEXC_FILE_ROOT").HasMaxLength(1024).HasColumnType("VARCHAR2(1024 BYTE)");
            entity.Property(e => e.FileName).HasColumnName("TEXC_FILE_NAME").HasMaxLength(1024).HasColumnType("VARCHAR2(1024 BYTE)");
            entity.Property(e => e.FileNameOut).HasColumnName("TEXC_FILE_NAME_OUT").HasMaxLength(1024).HasColumnType("VARCHAR2(1024 BYTE)");
            entity.Property(e => e.LastUpd).HasColumnName("TEXC_LAST_UPD").HasColumnType("DATE");
            entity.Property(e => e.UserUpdId).HasColumnName("TEXC_USER_UPD").HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "TEXC_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcPassoTest>(entity =>
        {
            entity.ToTable("MRC_PASSISTEST");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "PPST_");
            entity.Property(e => e.Id).HasColumnName("PPST_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Code).HasColumnName("PPST_CODE").HasMaxLength(20).HasColumnType("VARCHAR2(20 BYTE)");
            entity.Property(e => e.Label).HasColumnName("PPST_LABEL").HasMaxLength(60).HasColumnType("VARCHAR2(60 BYTE)");
            entity.Property(e => e.Description).HasColumnName("PPST_DESCRIPTION").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.ResultOk).HasColumnName("PPST_RESULT_OK").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.ResultFailed).HasColumnName("PPST_RESULT_FAILED").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            MapFlags(entity, "PPST_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcSchema>(entity =>
        {
            entity.ToTable("MRC_SCHEMI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "SCH_");
            entity.Property(e => e.Id).HasColumnName("SCH_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Description).HasColumnName("SCH_DESCRIPTION").HasMaxLength(1020).HasColumnType("VARCHAR2(1020 BYTE)");
            entity.Property(e => e.DocFormatId).HasColumnName("SCH_ID_DOC_FORMAT").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.SeparatorId).HasColumnName("SCH_ID_SEPARATOR_FORMAT").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.RecordTypeIdentifier).HasColumnName("SCH_RECORD_TYPE_IDENTIFIER").HasMaxLength(80).HasColumnType("VARCHAR2(80 BYTE)");
            MapFlag(entity.Property(e => e.HasHeader), "SCH_HAS_HEADER", "0");
            entity.Property(e => e.ExcelTemplateId).HasColumnName("SCH_ID_EXCEL_TEMPLATE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Note).HasColumnName("SCH_NOTE").HasMaxLength(1020).HasColumnType("VARCHAR2(1020 BYTE)");
            entity.Property(e => e.LastUpd).HasColumnName("SCH_LAST_UPD").HasColumnType("DATE");
            entity.Property(e => e.UserUpdId).HasColumnName("SCH_USER_UPD").HasColumnType("NUMBER(10,0)");
            MapFlag(entity.Property(e => e.CsvTerminator), "SCH_CSV_TERMINATOR", "0");
            MapFlags(entity, "SCH_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcCampoSchema>(entity =>
        {
            entity.ToTable("MRC_CAMPISCHEMA");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "CMSC_");
            entity.Property(e => e.Id).HasColumnName("CMSC_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.SchemaId).HasColumnName("CMSC_ID_SCHEMA").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Position).HasColumnName("CMSC_POSITION").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Name).HasColumnName("CMSC_NAME_FIELD").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.SourceName).HasColumnName("CMSC_SOURCE_NAME_FIELD").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.TypeId).HasColumnName("CMSC_ID_TYPE_VALUE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.PosStart).HasColumnName("CMSC_POSSTART").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Length).HasColumnName("CMSC_LENGTH").HasColumnType("NUMBER(10,0)");
            MapFlag(entity.Property(e => e.Required), "CMSC_REQUIRED", "0");
            entity.Property(e => e.ThousandSeparatorId).HasColumnName("CMSC_ID_SEPARATOR_THOUSAND").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.DecimalSeparatorId).HasColumnName("CMSC_ID_SEPARATOR_DECIMAL").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.DateFormatId).HasColumnName("CMSC_ID_DATEFORMAT").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Decimals).HasColumnName("CMSC_DECIMALS").HasColumnType("NUMBER(10,0)");
            MapFlag(entity.Property(e => e.Skip), "CMSC_SKIP", "0");
            entity.Property(e => e.Align).HasColumnName("CMSC_ALIGN").HasMaxLength(4).HasColumnType("VARCHAR2(4 BYTE)");
            MapFlag(entity.Property(e => e.Trim), "CMSC_TRIM", "0");
            entity.Property(e => e.Factor).HasColumnName("CMSC_FACTOR").HasColumnType("BINARY_DOUBLE");
            entity.Property(e => e.MinusPosition).HasColumnName("CMSC_MINUSPOSITION").HasMaxLength(4).HasColumnType("VARCHAR2(4 BYTE)");
            MapFlag(entity.Property(e => e.IsKey), "CMSC_IS_KEY_FIELDNAME", "0");
            MapFlag(entity.Property(e => e.IsRecordTypeIdentifier), "CMSC_IS_RECORD_TYPE_IDENTIFIER", "0");
            entity.Property(e => e.FixedValue).HasColumnName("CMSC_FIXED_VALUE").HasMaxLength(4000).HasColumnType("VARCHAR2(4000 BYTE)");
            entity.Property(e => e.Filler).HasColumnName("CMSC_FILLER").HasMaxLength(4).HasColumnType("VARCHAR2(4 BYTE)");
            entity.Property(e => e.Note).HasColumnName("CMSC_NOTE").HasMaxLength(1020).HasColumnType("VARCHAR2(1020 BYTE)");
            MapFlag(entity.Property(e => e.IsHeader), "CMSC_IS_HEADER", "0");
            MapFlags(entity, "CMSC_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcOutput>(entity =>
        {
            entity.ToTable("MRC_OUTPUT");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "OUT_");
            entity.Property(e => e.Id).HasColumnName("OUT_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Description).HasColumnName("OUT_DESCRIPTION").HasMaxLength(1020).HasColumnType("VARCHAR2(1020 BYTE)");
            entity.Property(e => e.Note).HasColumnName("OUT_NOTE").HasMaxLength(1020).HasColumnType("VARCHAR2(1020 BYTE)");
            entity.Property(e => e.LastUpd).HasColumnName("OUT_LAST_UPD").HasColumnType("DATE");
            entity.Property(e => e.UserUpdId).HasColumnName("OUT_USER_UPD").HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "OUT_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcCampoOutput>(entity =>
        {
            entity.ToTable("MRC_CAMPIOUTPUT");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "COUT_");
            entity.Property(e => e.Id).HasColumnName("COUT_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.OutputId).HasColumnName("COUT_ID_OUTPUT").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Position).HasColumnName("COUT_POSITION").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Name).HasColumnName("COUT_OUTPUT_FIELD_NAME").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.FixedValue).HasColumnName("COUT_FIXED_VALUE").HasMaxLength(2000).HasColumnType("VARCHAR2(2000 BYTE)");
            entity.Property(e => e.LastUpd).HasColumnName("COUT_LAST_UPD").HasColumnType("DATE");
            entity.Property(e => e.UserUpdId).HasColumnName("COUT_USER_UPD").HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "COUT_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcFlusso>(entity =>
        {
            entity.ToTable("MRC_FLUSSI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "FLU_");
            entity.Property(e => e.Id).HasColumnName("FLU_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Description).HasColumnName("FLU_DESCRIPTION").HasMaxLength(2000).HasColumnType("VARCHAR2(2000 BYTE)");
            entity.Property(e => e.FlowTypeId).HasColumnName("FLU_ID_FLOW_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.CompanyId).HasColumnName("FLU_ID_COMPANY").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.PlantId).HasColumnName("FLU_ID_PLANT").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.ActorId).HasColumnName("FLU_ID_ACTOR").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.DocTypeId).HasColumnName("FLU_ID_DOC_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.DeliveryTypeId).HasColumnName("FLU_ID_DELIVERY_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.OracleConnectionString).HasColumnName("FLU_ORACLE_CONNECTION_STRING").HasMaxLength(2000).HasColumnType("VARCHAR2(2000 BYTE)");
            entity.Property(e => e.Note).HasColumnName("FLU_NOTE").HasMaxLength(2000).HasColumnType("VARCHAR2(2000 BYTE)");
            entity.Property(e => e.CommonTable).HasColumnName("FLU_COMMON_TABLE").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.ProgrType).HasColumnName("FLU_PROGR_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Guid).HasColumnName("FLU_GUID").HasColumnType("RAW(16)");
            entity.Property(e => e.GatewayContext).HasColumnName("FLU_APPLICATION_ID_CONTEXT_GATEWAY").HasMaxLength(40).HasColumnType("VARCHAR2(40 BYTE)");
            entity.Property(e => e.CoreContext).HasColumnName("FLU_APPLICATION_ID_CONTEXT_CORE").HasMaxLength(40).HasColumnType("VARCHAR2(40 BYTE)");
            MapFlag(entity.Property(e => e.NotificationMail), "FLU_IS_NOT_MAIL", "0");
            entity.Property(e => e.MailTo).HasColumnName("FLU_NOT_MAIL_TO").HasMaxLength(1024).HasColumnType("VARCHAR2(1024 BYTE)");
            entity.Property(e => e.MailCcn).HasColumnName("FLU_NOT_MAIL_CCN").HasMaxLength(400).HasColumnType("VARCHAR2(400 BYTE)");
            entity.Property(e => e.MailBcn).HasColumnName("FLU_NOT_MAIL_BCN").HasMaxLength(400).HasColumnType("VARCHAR2(400 BYTE)");
            entity.Property(e => e.MailSubject).HasColumnName("FLU_NOT_MAIL_SUBJECT").HasMaxLength(1024).HasColumnType("VARCHAR2(1024 BYTE)");
            entity.Property(e => e.MailBody).HasColumnName("FLU_NOT_MAIL_BODY").HasMaxLength(2000).HasColumnType("VARCHAR2(2000 BYTE)");
            entity.Property(e => e.TestStep).HasColumnName("FLU_TEST_STEP").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.LastUpd).HasColumnName("FLU_LAST_UPD").HasColumnType("DATE");
            entity.Property(e => e.UserUpdId).HasColumnName("FLU_USER_UPD").HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "FLU_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
            entity.Property(e => e.CreationDate).HasColumnName("FLU_CREATION_DATE").HasColumnType("DATE");
            entity.Property(e => e.IndexInsert).HasColumnName("FLU_INDEX_INSERT").HasColumnType("NUMBER(10,0)");
            MapFlag(entity.Property(e => e.Scheduled), "FLU_IS_SCHEDULED", "0");
            MapFlag(entity.Property(e => e.IsTest), "FLU_IS_TEST", "0");
            entity.Property(e => e.NextRun).HasColumnName("FLU_SCHED_NEXT_RUN_TIME").HasColumnType("DATE");
            entity.Property(e => e.LastRun).HasColumnName("FLU_SCHED_LAST_RUN_TIME").HasColumnType("DATE");
            entity.Property(e => e.CurrentRun).HasColumnName("FLU_SCHED_CURRENT_RUN_TIME").HasColumnType("DATE");
            entity.Property(e => e.MailLastTime).HasColumnName("FLU_NOT_MAIL_LAST_TIME").HasColumnType("DATE");
            MapFlag(entity.Property(e => e.NotificationMailKo), "FLU_IS_NOT_MAIL_KO", "0");
            entity.Property(e => e.SpHostInfoMaster).HasColumnName("FLU_SP_HOST_INFO_MASTER").HasMaxLength(400).HasColumnType("VARCHAR2(400 BYTE)");
            MapFlag(entity.Property(e => e.ManualDelivery), "FLU_IS_TX_MANUAL", "0");
        });

        modelBuilder.Entity<MrcDatoFlusso>(entity =>
        {
            entity.ToTable("MRC_DATIFLUSSO");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "DTFL_");
            entity.Property(e => e.Id).HasColumnName("DTFL_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.FlowId).HasColumnName("DTFL_ID_FLOW").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.SchemaId).HasColumnName("DTFL_ID_SCHEMA").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.OutputId).HasColumnName("DTFL_ID_OUTPUT").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Progressive).HasColumnName("DTFL_PROGR").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Description).HasColumnName("DTFL_DESCRIPTION").HasMaxLength(1020).HasColumnType("VARCHAR2(1020 BYTE)");
            entity.Property(e => e.RecordTypeId).HasColumnName("DTFL_ID_RECORD_TYPE").HasColumnType("NUMBER(10,0)");
            MapFlag(entity.Property(e => e.MultiHeader), "DTFL_IS_MULTI_HEADER", "0");
            entity.Property(e => e.TransferTypeId).HasColumnName("DTFL_ID_TRANSFER_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.SourceName).HasColumnName("DTFL_SOURCE_NAME").HasMaxLength(1000).HasColumnType("VARCHAR2(1000 BYTE)");
            entity.Property(e => e.SourcePath).HasColumnName("DTFL_SOURCE_PATH").HasMaxLength(1000).HasColumnType("VARCHAR2(1000 BYTE)");
            entity.Property(e => e.SourceUsername).HasColumnName("DTFL_SOURCE_USERNAME").HasMaxLength(320).HasColumnType("VARCHAR2(320 BYTE)");
            entity.Property(e => e.SourcePassword).HasColumnName("DTFL_SOURCE_PASSWORD").HasMaxLength(320).HasColumnType("VARCHAR2(320 BYTE)");
            MapFlag(entity.Property(e => e.Required), "DTFL_REQUIRED", "1");
            entity.Property(e => e.KeyFile).HasColumnName("DTFL_KEY_FILE").HasMaxLength(800).HasColumnType("VARCHAR2(800 BYTE)");
            MapFlag(entity.Property(e => e.FileUnique), "DTFL_IS_FILE_UNIQUE", "0");
            entity.Property(e => e.FileAppend).HasColumnName("DTFL_FILE_APPEND").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.FileNameHostProcedure).HasColumnName("DTFL_FILE_NAME_HOST_PROCEDURE").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.TrafficLight).HasColumnName("DTFL_TRAFFICLIGHT_FILE_NAME").HasMaxLength(80).HasColumnType("VARCHAR2(80 BYTE)");
            MapFlag(entity.Property(e => e.RemoveNonCompliant), "DTFL_CHK_FILE_COMPLIANTS_FLAG", "0");
            entity.Property(e => e.ErrorTypeId).HasColumnName("DTFL_ID_ERROR_TYPE").HasColumnType("NUMBER(10,0)");
            MapFlag(entity.Property(e => e.CheckHost), "DTFL_CHK_HOST_FLAG", "0");
            entity.Property(e => e.CheckHostProcedure).HasColumnName("DTFL_CHK_HOST_PROCEDURE").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.DestinationTypeId).HasColumnName("DTFL_ID_DESTINATION_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.HostProcedure).HasColumnName("DTFL_HOST_PROCEDURE").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.Destination).HasColumnName("DTFL_DESTINATION").HasMaxLength(400).HasColumnType("VARCHAR2(400 BYTE)");
            entity.Property(e => e.MailTo).HasColumnName("DTFL_MAIL_TO").HasMaxLength(3800).HasColumnType("VARCHAR2(3800 BYTE)");
            entity.Property(e => e.MailCcn).HasColumnName("DTFL_MAIL_CCN").HasMaxLength(400).HasColumnType("VARCHAR2(400 BYTE)");
            entity.Property(e => e.MailBcn).HasColumnName("DTFL_MAIL_BCN").HasMaxLength(400).HasColumnType("VARCHAR2(400 BYTE)");
            entity.Property(e => e.MailSubject).HasColumnName("DTFL_MAIL_SUBJECT").HasMaxLength(1024).HasColumnType("VARCHAR2(1024 BYTE)");
            entity.Property(e => e.MailBody).HasColumnName("DTFL_MAIL_BODY").HasMaxLength(2000).HasColumnType("VARCHAR2(2000 BYTE)");
            entity.Property(e => e.Note).HasColumnName("DTFL_NOTE").HasMaxLength(2000).HasColumnType("VARCHAR2(2000 BYTE)");
            MapFlags(entity, "DTFL_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
            MapFlag(entity.Property(e => e.LastFieldVariable), "DTFL_LAST_FIELD_SIZE_VARIABLE", "0");
            MapFlag(entity.Property(e => e.AcceptEmptyFile), "DTFL_ACCEPT_EMPTY_FILE", "0");
            entity.Property(e => e.FileEncode).HasColumnName("DTFL_FILE_ENCODE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.SshKey).HasColumnName("DTFL_SSHKEY").HasMaxLength(400).HasColumnType("VARCHAR2(400 BYTE)");
            entity.Property(e => e.MailInfoProcedure).HasColumnName("DTFL_SP_HOST_MAIL_INFO").HasMaxLength(400).HasColumnType("VARCHAR2(400 BYTE)");
            MapFlag(entity.Property(e => e.Extraction), "DTFL_IS_ESTRAZIONE", "0");
        });

        modelBuilder.Entity<MrcOutputFlusso>(entity =>
        {
            entity.ToTable("MRC_OUTPUTFLUSSO");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "OUFL_");
            entity.Property(e => e.Id).HasColumnName("OUFL_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.FlowId).HasColumnName("OUFL_ID_FLOW").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.FieldId).HasColumnName("OUFL_ID_FIELD").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Position).HasColumnName("OUFL_POSITION").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Name).HasColumnName("OUFL_OUTPUT_FIELD_NAME").HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.FixedValue).HasColumnName("OUFL_FIXED_VALUE").HasMaxLength(2000).HasColumnType("VARCHAR2(2000 BYTE)");
            entity.Property(e => e.LastUpd).HasColumnName("OUFL_LAST_UPD").HasColumnType("DATE");
            entity.Property(e => e.UserUpdId).HasColumnName("OUFL_USER_UPD").HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "OUFL_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcPianificazione>(entity =>
        {
            entity.ToTable("MRC_PIANIFICAZIONI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "PIAN_");
            entity.Property(e => e.Id).HasColumnName("PIAN_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.ItemId).HasColumnName("PIAN_ID_ITEM").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.OwnerSid).HasColumnName("PIAN_OWNER_SID").HasMaxLength(80).HasColumnType("VARCHAR2(80 BYTE)");
            entity.Property(e => e.FrequencyType).HasColumnName("PIAN_FREQ_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Interval).HasColumnName("PIAN_FREQ_INTERVAL").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.SubdayType).HasColumnName("PIAN_FREQ_SUBDAY_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.SubdayInterval).HasColumnName("PIAN_FREQ_SUBDAY_INTERVAL").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.RelativeInterval).HasColumnName("PIAN_FREQ_RELATIVE_INTERVAL").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.RecurrenceFactor).HasColumnName("PIAN_FREQ_RECURRENCE_FACTOR").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.StartDate).HasColumnName("PIAN_ACTIVE_START_DATE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.EndDate).HasColumnName("PIAN_ACTIVE_END_DATE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.StartTime).HasColumnName("PIAN_ACTIVE_START_TIME").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.EndTime).HasColumnName("PIAN_ACTIVE_END_TIME").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.LastUpd).HasColumnName("PIAN_LAST_UPD").HasColumnType("DATE");
            entity.Property(e => e.UserUpdId).HasColumnName("PIAN_USER_UPD").HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "PIAN_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
            entity.Property(e => e.LastCheck).HasColumnName("PIAN_LAST_CHK_DATE").HasColumnType("DATE");
        });

        modelBuilder.Entity<MrcDocumentoFlusso>(entity =>
        {
            entity.ToTable("MRC_DOCUMENTIFLUSSO");
            entity.HasKey(e => e.Guid);
            MapAudit(entity, "DCFL_");
            entity.Property(e => e.Guid).HasColumnName("DCFL_GUID").HasMaxLength(160).HasColumnType("VARCHAR2(160 BYTE)");
            entity.Property(e => e.FlowId).HasColumnName("DCFL_ID_FLOW").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.FileRoot).HasColumnName("DCFL_FILE_ROOT").HasMaxLength(100).HasColumnType("VARCHAR2(100 BYTE)");
            entity.Property(e => e.FilePath).HasColumnName("DCFL_FILE_PATH").HasMaxLength(1200).HasColumnType("VARCHAR2(1200 BYTE)");
            entity.Property(e => e.Name).HasColumnName("DCFL_NAME").HasMaxLength(800).HasColumnType("VARCHAR2(800 BYTE)");
            entity.Property(e => e.Extension).HasColumnName("DCFL_EXTENSION").HasMaxLength(20).HasColumnType("VARCHAR2(20 BYTE)");
            entity.Property(e => e.Description).HasColumnName("DCFL_DESCRIPTION").HasMaxLength(2000).HasColumnType("VARCHAR2(2000 BYTE)");
            entity.Property(e => e.Note).HasColumnName("DCFL_NOTE").HasMaxLength(4000).HasColumnType("VARCHAR2(4000 BYTE)");
            entity.Property(e => e.UploadedAt).HasColumnName("DCFL_DATE_UPDALOAD").HasColumnType("DATE");
            MapFlags(entity, "DCFL_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcTestFlusso>(entity =>
        {
            entity.ToTable("MRC_TESTFLUSSO");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "TSFL_");
            entity.Property(e => e.Id).HasColumnName("TSFL_ID").HasColumnType("NUMBER(19,0)").UseIdentityColumn();
            entity.Property(e => e.FlowId).HasColumnName("TSFL_ID_FLOW").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.ButtonId).HasColumnName("TSFL_ID_TEST_BUTTON").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.StatusCode).HasColumnName("TSFL_STEP_STATUS_CODE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Status).HasColumnName("TSFL_STEP_STATUS").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.LastUpd).HasColumnName("TSFL_LAST_UPD").HasColumnType("DATE");
            entity.Property(e => e.UserUpdId).HasColumnName("TSFL_USER_UPD").HasColumnType("NUMBER(10,0)");
        });

        modelBuilder.Entity<MrcContatore>(entity =>
        {
            entity.ToTable("MRC_CONTATORI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "CNT_");
            entity.Property(e => e.Id).HasColumnName("CNT_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.PlantId).HasColumnName("CNT_ID_PLANT").IsRequired().HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.ActorId).HasColumnName("CNT_ID_ACTOR").IsRequired().HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.DocTypeId).HasColumnName("CNT_ID_DOC_TYPE").IsRequired().HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Progressive).HasColumnName("CNT_PROGR").IsRequired().HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "CNT_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
            entity.HasIndex(e => new { e.PlantId, e.ActorId, e.DocTypeId }).IsUnique().HasDatabaseName("UK_MRC_CONTATORI_CHIAVE");
            entity.HasIndex(e => e.ActorId).HasDatabaseName("NDX_MRC_CONTATORI_IDACTOR");
            entity.HasIndex(e => e.DocTypeId).HasDatabaseName("NDX_MRC_CONTATORI_IDDOCTYPE");
            entity.HasOne<MrcAttore>()
                .WithMany()
                .HasForeignKey(e => e.ActorId)
                .HasConstraintName("FK_MRC_CONTATORI_ATTORI")
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<MrcTipoDocumento>()
                .WithMany()
                .HasForeignKey(e => e.DocTypeId)
                .HasConstraintName("FK_MRC_CONTATORI_TIPIDOCUMENTO")
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MrcConfigurazione>(entity =>
        {
            entity.ToTable("MRC_CONFIGURAZIONI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "CFG_");
            entity.Property(e => e.Id).HasColumnName("CFG_ID").HasColumnType("NUMBER(10,0)").ValueGeneratedNever();
            entity.Property(e => e.Sort).HasColumnName("CFG_SORT").IsRequired().HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Key).HasColumnName("CFG_KEY").IsRequired().HasMaxLength(200).HasColumnType("VARCHAR2(200 BYTE)");
            entity.Property(e => e.Description).HasColumnName("CFG_DESCRIPTION").HasMaxLength(4000).HasColumnType("VARCHAR2(4000 BYTE)");
            entity.Property(e => e.Value).HasColumnName("CFG_VALUE").HasMaxLength(4000).HasColumnType("VARCHAR2(4000 BYTE)");
            entity.Property(e => e.Password).HasColumnName("CFG_PASSWORD").HasConversion(FlagConverter).HasDefaultValueSql("0");
            MapFlags(entity, "CFG_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
            entity.HasIndex(e => e.Key).IsUnique().HasDatabaseName("UK_MRC_CONFIGURAZIONI_KEY");
        });
    }

    private static void MapLookup<T>(EntityTypeBuilder<T> entity, string table, string prefix)
        where T : MrcLookup
    {
        entity.ToTable(table);
        entity.HasKey(e => e.Id);
        MapAudit(entity, prefix);
        entity.Property(e => e.Id).HasColumnName(prefix + "ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
        entity.Property(e => e.Description).HasColumnName(prefix + "DESCRIPTION").HasMaxLength(1020).HasColumnType("VARCHAR2(1020 BYTE)");
        MapFlags(entity, prefix, e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
    }
}
