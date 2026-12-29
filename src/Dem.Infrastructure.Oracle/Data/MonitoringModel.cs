using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dem.Infrastructure.Oracle.Data;

public partial class MercurioDbContext
{
    public DbSet<MrcTrasmissione> Trasmissioni => Set<MrcTrasmissione>();

    public DbSet<MrcDatoTrasmissione> DatiTrasmissione => Set<MrcDatoTrasmissione>();

    public DbSet<MrcLogEvento> LogEventi => Set<MrcLogEvento>();

    public DbSet<MrcScartoHost> ScartiHost => Set<MrcScartoHost>();

    public DbSet<MrcTipoEvento> TipiEvento => Set<MrcTipoEvento>();

    public DbSet<MrcSorgenteEvento> SorgentiEvento => Set<MrcSorgenteEvento>();

    public DbSet<MrcCodiceErrore> CodiciErrore => Set<MrcCodiceErrore>();

    public DbSet<MrcCodiceStatoTrasmissione> CodiciStatoTrasmissione => Set<MrcCodiceStatoTrasmissione>();

    public DbSet<MrcMonCompagnia> MonCompagnie => Set<MrcMonCompagnia>();

    public DbSet<MrcMonStabilimento> MonStabilimenti => Set<MrcMonStabilimento>();

    public DbSet<MrcMonAttore> MonAttori => Set<MrcMonAttore>();

    public DbSet<MrcMonTipoDocumento> MonTipiDocumento => Set<MrcMonTipoDocumento>();

    public DbSet<MrcMonFlusso> MonFlussi => Set<MrcMonFlusso>();

    public DbSet<MrcMonDatoFlusso> MonDatiFlusso => Set<MrcMonDatoFlusso>();

    public DbSet<MrcSincronizzazione> Sincronizzazioni => Set<MrcSincronizzazione>();

    private static void MapMonitoringTables(ModelBuilder modelBuilder)
    {
        ReadOnly<MrcTrasmissione>(modelBuilder, "MRC_TRASMISSIONI", entity =>
        {
            entity.Property(e => e.Id).HasColumnName("TRS_ID").HasColumnType("NUMBER(19,0)");
            entity.Property(e => e.IdDeliveryType).HasColumnName("TRS_ID_DELIVERY_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.IdFlow).HasColumnName("TRS_ID_FLOW").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.DateReception).HasColumnName("TRS_DATE_RECEPTION").HasColumnType("TIMESTAMP(3)");
            entity.Property(e => e.DateProcess).HasColumnName("TRS_DATE_PROCESS").HasColumnType("TIMESTAMP(3)");
            entity.Property(e => e.IdPlant).HasColumnName("TRS_ID_PLANT").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.IdActor).HasColumnName("TRS_ID_ACTOR").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.DocKey).HasColumnName("TRS_DOC_KEY").HasMaxLength(20).HasColumnType("VARCHAR2(20 CHAR)");
            entity.Property(e => e.DocInfoMaster).HasColumnName("TRS_DOC_INFO_MASTER").HasMaxLength(500).HasColumnType("VARCHAR2(500 CHAR)");
            entity.Property(e => e.Status).HasColumnName("TRS_STATUS").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.EventType).HasColumnName("TRS_EVENT_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.ErrorTypeHost).HasColumnName("TRS_ERROR_TYPE_HOST").HasMaxLength(200).HasColumnType("VARCHAR2(200 CHAR)");
        });

        ReadOnly<MrcDatoTrasmissione>(modelBuilder, "MRC_DATITRASMISSIONE", entity =>
        {
            entity.Property(e => e.Id).HasColumnName("DTRS_ID").HasColumnType("NUMBER(19,0)");
            entity.Property(e => e.IdTrans).HasColumnName("DTRS_ID_TRANS").HasColumnType("NUMBER(19,0)");
            entity.Property(e => e.IdFlowData).HasColumnName("DTRS_ID_FLOW_DATA").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.FileName).HasColumnName("DTRS_FILE_NAME").HasMaxLength(256).HasColumnType("VARCHAR2(256 CHAR)");
        });

        ReadOnly<MrcLogEvento>(modelBuilder, "MRC_LOGEVENTI", entity =>
        {
            entity.Property(e => e.Id).HasColumnName("LGEV_ID").HasColumnType("NUMBER(19,0)");
            entity.Property(e => e.IdRef).HasColumnName("LGEV_ID_REF").HasColumnType("NUMBER(19,0)");
            entity.Property(e => e.EventType).HasColumnName("LGEV_EVENT_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.EventSource).HasColumnName("LGEV_EVENT_SOURCE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.EventSourceDetail).HasColumnName("LGEV_EVENT_SOURCE_DETAIL").HasMaxLength(2000).HasColumnType("VARCHAR2(2000 CHAR)");
            entity.Property(e => e.EventDescription).HasColumnName("LGEV_EVENT_DESCRIPTION").HasMaxLength(2000).HasColumnType("VARCHAR2(2000 CHAR)");
            entity.Property(e => e.EventResultCode).HasColumnName("LGEV_EVENT_RESULT_CODE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.EventDate).HasColumnName("LGEV_EVENT_DATE").HasColumnType("TIMESTAMP(3)");
            entity.Property(e => e.ErrorCode).HasColumnName("LGEV_ERROR_CODE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.IdUser).HasColumnName("LGEV_ID_USER").HasColumnType("NUMBER(10,0)");
        });

        ReadOnly<MrcScartoHost>(modelBuilder, "MRC_SCARTIHOST", entity =>
        {
            entity.Property(e => e.IdRow).HasColumnName("SCHO_IDROW").HasColumnType("NUMBER(19,0)");
            entity.Property(e => e.IdTrans).HasColumnName("SCHO_IDTRANS").HasColumnType("NUMBER(19,0)");
            entity.Property(e => e.DateIns).HasColumnName("SCHO_DATEINS").HasColumnType("DATE");
            entity.Property(e => e.Text).HasColumnName("SCHO_TEXTFLD").HasMaxLength(4000).HasColumnType("VARCHAR2(4000 BYTE)");
            entity.Property(e => e.Status).HasColumnName("SCHO_STATUS").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Log).HasColumnName("SCHO_LOG").HasMaxLength(256).HasColumnType("VARCHAR2(256 CHAR)");
        });

        ReadOnly<MrcTipoEvento>(modelBuilder, "MRC_TIPIEVENTO", entity =>
        {
            entity.Property(e => e.Code).HasColumnName("TPEV_CODE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Description).HasColumnName("TPEV_DESCRIPTION").HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
        });

        ReadOnly<MrcSorgenteEvento>(modelBuilder, "MRC_SORGENTIEVENTO", entity =>
        {
            entity.Property(e => e.Code).HasColumnName("SREV_CODE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Description).HasColumnName("SREV_DESCRIPTION").HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
        });

        ReadOnly<MrcCodiceErrore>(modelBuilder, "MRC_CODICIERRORE", entity =>
        {
            entity.Property(e => e.Code).HasColumnName("CDER_CODE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Description).HasColumnName("CDER_DESCRIPTION").HasMaxLength(500).HasColumnType("VARCHAR2(500 CHAR)");
        });

        ReadOnly<MrcCodiceStatoTrasmissione>(modelBuilder, "MRC_CODICISTATOTRASMISSIONE", entity =>
        {
            entity.Property(e => e.Id).HasColumnName("CDST_ID").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.StatusCode).HasColumnName("CDST_STATUS_CODE").HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
            entity.Property(e => e.Description).HasColumnName("CDST_DESCRIPTION").HasMaxLength(255).HasColumnType("VARCHAR2(255 CHAR)");
        });

        ReadOnly<MrcMonCompagnia>(modelBuilder, "MRC_MONCOMPAGNIE", entity =>
        {
            entity.Property(e => e.Id).HasColumnName("MCMP_ID").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Code).HasColumnName("MCMP_CODE").HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
            entity.Property(e => e.Description).HasColumnName("MCMP_DESCRIPTION").HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
        });

        ReadOnly<MrcMonStabilimento>(modelBuilder, "MRC_MONSTABILIMENTI", entity =>
        {
            entity.Property(e => e.Id).HasColumnName("MSTB_ID").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Code).HasColumnName("MSTB_CODE").HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
            entity.Property(e => e.Description).HasColumnName("MSTB_DESCRIPTION").HasMaxLength(255).HasColumnType("VARCHAR2(255 CHAR)");
            entity.Property(e => e.IdCompany).HasColumnName("MSTB_ID_COMPANY").HasColumnType("NUMBER(10,0)");
        });

        ReadOnly<MrcMonAttore>(modelBuilder, "MRC_MONATTORI", entity =>
        {
            entity.Property(e => e.Id).HasColumnName("MATT_ID").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Guid).HasColumnName("MATT_ACTGUID").HasColumnType("RAW(16)");
            entity.Property(e => e.Code).HasColumnName("MATT_CODE").HasMaxLength(10).HasColumnType("VARCHAR2(10 CHAR)");
            entity.Property(e => e.Description).HasColumnName("MATT_DESCRIPTION").HasMaxLength(255).HasColumnType("VARCHAR2(255 CHAR)");
        });

        ReadOnly<MrcMonTipoDocumento>(modelBuilder, "MRC_MONTIPIDOCUMENTO", entity =>
        {
            entity.Property(e => e.Id).HasColumnName("MTDO_ID").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Description).HasColumnName("MTDO_DESCRIPTION").HasMaxLength(255).HasColumnType("VARCHAR2(255 CHAR)");
        });

        ReadOnly<MrcMonFlusso>(modelBuilder, "MRC_MONFLUSSI", entity =>
        {
            entity.Property(e => e.Id).HasColumnName("MFLU_ID").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Guid).HasColumnName("MFLU_GUID").HasColumnType("RAW(16)");
            entity.Property(e => e.Description).HasColumnName("MFLU_DESCRIPTION").HasMaxLength(500).HasColumnType("VARCHAR2(500 CHAR)");
            entity.Property(e => e.IdCompany).HasColumnName("MFLU_ID_COMPANY").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.IdPlant).HasColumnName("MFLU_ID_PLANT").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.IdActor).HasColumnName("MFLU_ID_ACTOR").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.IdDocType).HasColumnName("MFLU_ID_DOC_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.IdDeliveryType).HasColumnName("MFLU_ID_DELIVERY_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Active).HasColumnName("MFLU_ACTIVE").HasConversion(FlagConverter);
            entity.Property(e => e.Deleted).HasColumnName("MFLU_DELETED").HasConversion(FlagConverter);
        });

        ReadOnly<MrcMonDatoFlusso>(modelBuilder, "MRC_MONDATIFLUSSO", entity =>
        {
            entity.Property(e => e.Id).HasColumnName("MDFL_ID").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Description).HasColumnName("MDFL_DESCRIPTION").HasMaxLength(255).HasColumnType("VARCHAR2(255 CHAR)");
        });

        ReadOnly<MrcSincronizzazione>(modelBuilder, "MRC_SINCRONIZZAZIONI", entity =>
        {
            entity.Property(e => e.Id).HasColumnName("SINC_ID").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Name).HasColumnName("SINC_NAME").HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
            entity.Property(e => e.LastOk).HasColumnName("SINC_LAST_OK").HasColumnType("TIMESTAMP(3)");
        });
    }

    private static void ReadOnly<T>(ModelBuilder modelBuilder, string table, Action<EntityTypeBuilder<T>> map)
        where T : class =>
        modelBuilder.Entity<T>(entity =>
        {
            entity.ToTable(table);
            entity.HasNoKey();
            map(entity);
        });
}
