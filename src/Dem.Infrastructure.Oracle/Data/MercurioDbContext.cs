using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Dem.Infrastructure.Oracle.Data;

public partial class MercurioDbContext : DbContext
{
    public MercurioDbContext(DbContextOptions<MercurioDbContext> options)
        : base(options)
    {
    }

    public DbSet<MrcCompagnia> Compagnie => Set<MrcCompagnia>();

    public DbSet<MrcStabilimento> Stabilimenti => Set<MrcStabilimento>();

    public DbSet<MrcAttore> Attori => Set<MrcAttore>();

    public DbSet<MrcTipoDocumento> TipiDocumento => Set<MrcTipoDocumento>();

    public DbSet<MrcAttoreStabilimento> AttoriStabilimenti => Set<MrcAttoreStabilimento>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MrcCompagnia>(entity =>
        {
            entity.ToTable("MRC_COMPAGNIE");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "CMP_");

            entity.Property(e => e.Id).HasColumnName("CMP_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Code).HasColumnName("CMP_CODE").IsRequired().HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
            entity.Property(e => e.Description).HasColumnName("CMP_DESCRIPTION").IsRequired().HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
            MapFlags(entity, "CMP_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcStabilimento>(entity =>
        {
            entity.ToTable("MRC_STABILIMENTI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "STB_");

            entity.Property(e => e.Id).HasColumnName("STB_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Code).HasColumnName("STB_CODE").IsRequired().HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
            entity.Property(e => e.Description).HasColumnName("STB_DESCRIPTION").IsRequired().HasMaxLength(255).HasColumnType("VARCHAR2(255 CHAR)");
            entity.Property(e => e.PlantMasterCode).HasColumnName("STB_PLANT_MASTER_CODE").HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
            entity.Property(e => e.OrderView).HasColumnName("STB_ORDER_VIEW").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.IdCompany).HasColumnName("STB_ID_COMPANY").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.RxMail).HasColumnName("STB_RX_MAIL").HasMaxLength(100).HasColumnType("VARCHAR2(100 CHAR)");
            entity.Property(e => e.RxMailServerPop).HasColumnName("STB_RX_MAIL_SERVER_POP").HasMaxLength(100).HasColumnType("VARCHAR2(100 CHAR)");
            entity.Property(e => e.RxMailPort).HasColumnName("STB_RX_MAIL_PORT").HasMaxLength(8).HasColumnType("VARCHAR2(8 CHAR)");
            entity.Property(e => e.RxMailUserId).HasColumnName("STB_RX_MAIL_USER_ID").HasMaxLength(25).HasColumnType("VARCHAR2(25 CHAR)");
            entity.Property(e => e.RxMailPwd).HasColumnName("STB_RX_MAIL_PWD").HasMaxLength(15).HasColumnType("VARCHAR2(15 CHAR)");
            entity.Property(e => e.TxMail).HasColumnName("STB_TX_MAIL").HasMaxLength(100).HasColumnType("VARCHAR2(100 CHAR)");
            entity.Property(e => e.TxMailServerPop).HasColumnName("STB_TX_MAIL_SERVER_POP").HasMaxLength(100).HasColumnType("VARCHAR2(100 CHAR)");
            entity.Property(e => e.TxMailPort).HasColumnName("STB_TX_MAIL_PORT").HasMaxLength(8).HasColumnType("VARCHAR2(8 CHAR)");
            entity.Property(e => e.TxMailUserId).HasColumnName("STB_TX_MAIL_USER_ID").HasMaxLength(25).HasColumnType("VARCHAR2(25 CHAR)");
            entity.Property(e => e.TxMailPwd).HasColumnName("STB_TX_MAIL_PWD").HasMaxLength(100).HasColumnType("VARCHAR2(100 CHAR)");
            entity.Property(e => e.OracleConnectionString).HasColumnName("STB_ORACLE_CONNECTION_STRING").HasMaxLength(500).HasColumnType("VARCHAR2(500 CHAR)");
            entity.Property(e => e.LocalXmlQueuePath).HasColumnName("STB_LOCAL_XML_QUEUE_PATH").HasMaxLength(500).HasColumnType("VARCHAR2(500 CHAR)");
            MapFlags(entity, "STB_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
            entity.HasIndex(e => e.IdCompany).HasDatabaseName("NDX_MRC_STABILIMENTI_IDCOMPANY");
            entity.HasOne<MrcCompagnia>()
                .WithMany()
                .HasForeignKey(e => e.IdCompany)
                .HasConstraintName("FK_MRC_STABILIMENTI_COMPAGNIE")
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MrcAttore>(entity =>
        {
            entity.ToTable("MRC_ATTORI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "ATT_");

            entity.Property(e => e.Id).HasColumnName("ATT_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.ActGuid).HasColumnName("ATT_ACTGUID").IsRequired().HasColumnType("RAW(16)").HasDefaultValueSql("SYS_GUID()");
            entity.Property(e => e.Code).HasColumnName("ATT_CODE").IsRequired().HasMaxLength(10).HasColumnType("VARCHAR2(10 CHAR)");
            entity.Property(e => e.IdCompany).HasColumnName("ATT_ID_COMPANY").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Description).HasColumnName("ATT_DESCRIPTION").IsRequired().HasMaxLength(255).HasColumnType("VARCHAR2(255 CHAR)");
            entity.Property(e => e.UserUpdId).HasColumnName("ATT_USER_UPD").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.LastUpd).HasColumnName("ATT_LAST_UPD").IsRequired().HasColumnType("DATE").HasDefaultValueSql("SYSDATE").ValueGeneratedOnAdd();
            MapFlags(entity, "ATT_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
            entity.HasOne<MrcCompagnia>()
                .WithMany()
                .HasForeignKey(e => e.IdCompany)
                .HasConstraintName("FK_MRC_ATTORI_COMPAGNIE")
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MrcTipoDocumento>(entity =>
        {
            entity.ToTable("MRC_TIPIDOCUMENTO");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "TDOC_");

            entity.Property(e => e.Id).HasColumnName("TDOC_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Code).HasColumnName("TDOC_CODE").IsRequired().HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
            entity.Property(e => e.Description).HasColumnName("TDOC_DESCRIPTION").IsRequired().HasMaxLength(255).HasColumnType("VARCHAR2(255 CHAR)");
            entity.Property(e => e.IdCategory).HasColumnName("TDOC_ID_CATEGORY").IsRequired().HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "TDOC_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcAttoreStabilimento>(entity =>
        {
            entity.ToTable("MRC_ATTORISTABILIMENTI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "ATTSTB_");

            entity.Property(e => e.Id).HasColumnName("ATTSTB_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.IdActor).HasColumnName("ATTSTB_ID_ACTOR").IsRequired().HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.IdPlant).HasColumnName("ATTSTB_ID_PLANT").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.LastUpd).HasColumnName("ATTSTB_LAST_UPD").IsRequired().HasColumnType("DATE").HasDefaultValueSql("SYSDATE").ValueGeneratedOnAdd();
            entity.Property(e => e.UserUpdId).HasColumnName("ATTSTB_USER_UPD").HasColumnType("NUMBER(10,0)");
            MapFlags(entity, "ATTSTB_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);

            entity.HasOne<MrcAttore>()
                .WithMany()
                .HasForeignKey(e => e.IdActor)
                .HasConstraintName("FK_MRC_ATTORISTABILIMENTI_ATTORI")
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<MrcStabilimento>()
                .WithMany()
                .HasForeignKey(e => e.IdPlant)
                .HasConstraintName("FK_MRC_ATTORISTABILIMENTI_STABILIMENTI")
                .OnDelete(DeleteBehavior.Restrict);
        });

        MapUserTables(modelBuilder);
        MapCatalogTables(modelBuilder);
        MapMonitoringTables(modelBuilder);
        MapJsonTables(modelBuilder);
    }

    private static void MapAudit<T>(EntityTypeBuilder<T> entity, string prefix)
        where T : class, IMrcAudit
    {
        entity.Property(e => e.DataIns).HasColumnName(prefix + "DATAINS").HasColumnType("DATE");
        entity.Property(e => e.UserIns).HasColumnName(prefix + "USERINS").HasMaxLength(60).HasColumnType("VARCHAR2(60 BYTE)");
        entity.Property(e => e.PcIns).HasColumnName(prefix + "PCINS").HasMaxLength(60).HasColumnType("VARCHAR2(60 BYTE)");
        entity.Property(e => e.DataUpd).HasColumnName(prefix + "DATAUPD").HasColumnType("DATE");
        entity.Property(e => e.UserUpd).HasColumnName(prefix + "USERUPD").HasMaxLength(60).HasColumnType("VARCHAR2(60 BYTE)");
        entity.Property(e => e.PcUpd).HasColumnName(prefix + "PCUPD").HasMaxLength(60).HasColumnType("VARCHAR2(60 BYTE)");
        entity.Property(e => e.Seq).HasColumnName(prefix + "SEQ").HasColumnType("NUMBER(12,0)");
    }

    private static void MapFlags<T>(
        EntityTypeBuilder<T> entity,
        string prefix,
        System.Linq.Expressions.Expression<Func<T, bool?>> active,
        System.Linq.Expressions.Expression<Func<T, bool?>> deleted,
        System.Linq.Expressions.Expression<Func<T, bool?>> hidden,
        System.Linq.Expressions.Expression<Func<T, bool?>> isSystem)
        where T : class
    {
        MapFlag(entity.Property(active), prefix + "ACTIVE", "1");
        MapFlag(entity.Property(deleted), prefix + "DELETED", "0");
        MapFlag(entity.Property(hidden), prefix + "HIDDEN", "0");
        MapFlag(entity.Property(isSystem), prefix + "SYSTEM", "0");
    }

    private static readonly BoolToZeroOneConverter<int> FlagConverter = new();

    private static void MapFlag(PropertyBuilder<bool?> property, string column, string defaultSql)
    {
        // 0/1, non TRUE/FALSE: Oracle rifiuta il letterale FALSE (ORA-00904).
        // Il provider legge NUMBER(1) come Int32, quindi la conversione non può passare da bool.
        property.HasColumnName(column)
            .HasConversion(FlagConverter)
            .HasDefaultValueSql(defaultSql);
    }
}
