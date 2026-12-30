using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.Data;

/// <summary>Tabelle di docs/proposta-tabelle-profili-json-oracle.sql: un test confronta le due definizioni.</summary>
public partial class MercurioDbContext
{
    public DbSet<MrcJsonContratto> JsonContratti => Set<MrcJsonContratto>();

    public DbSet<MrcJsonProfilo> JsonProfili => Set<MrcJsonProfilo>();

    public DbSet<MrcJsonVersione> JsonVersioni => Set<MrcJsonVersione>();

    private static void MapJsonTables(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MrcJsonContratto>(entity =>
        {
            entity.ToTable("MRC_JSONCONTRATTI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "JCNT_");
            entity.Property(e => e.Seq).IsConcurrencyToken();
            entity.Property(e => e.Id).HasColumnName("JCNT_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Name).HasColumnName("JCNT_NAME").IsRequired().HasMaxLength(255).HasColumnType("VARCHAR2(255 CHAR)");
            entity.Property(e => e.Version).HasColumnName("JCNT_VERSION").HasMaxLength(50).HasColumnType("VARCHAR2(50 CHAR)");
            entity.Property(e => e.Document).HasColumnName("JCNT_DOCUMENT").IsRequired().HasColumnType("BLOB");
            entity.Property(e => e.Fingerprint).HasColumnName("JCNT_FINGERPRINT").IsRequired().HasMaxLength(64).HasColumnType("VARCHAR2(64 CHAR)");
            MapFlags(entity, "JCNT_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcJsonProfilo>(entity =>
        {
            entity.ToTable("MRC_JSONPROFILI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "JPRF_");
            entity.Property(e => e.Seq).IsConcurrencyToken();
            entity.Property(e => e.Id).HasColumnName("JPRF_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.Name).HasColumnName("JPRF_NAME").IsRequired().HasMaxLength(255).HasColumnType("VARCHAR2(255 CHAR)");
            entity.Property(e => e.DeliveryTypeId).HasColumnName("JPRF_ID_DELIVERY_TYPE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.SchemaId).HasColumnName("JPRF_ID_SCHEMA").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Note).HasColumnName("JPRF_NOTE").HasMaxLength(1000).HasColumnType("VARCHAR2(1000 CHAR)");
            MapFlags(entity, "JPRF_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcJsonVersione>(entity =>
        {
            entity.ToTable("MRC_JSONVERSIONI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "JPVR_");
            entity.Property(e => e.Seq).IsConcurrencyToken();
            entity.Property(e => e.Id).HasColumnName("JPVR_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.ProfileId).HasColumnName("JPVR_ID_PROFILE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Version).HasColumnName("JPVR_VERSION").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.Status).HasColumnName("JPVR_STATUS").IsRequired().HasMaxLength(1).HasColumnType("VARCHAR2(1 CHAR)");
            entity.Property(e => e.Document).HasColumnName("JPVR_DOCUMENT").IsRequired().HasColumnType("BLOB");
            entity.Property(e => e.Fingerprint).HasColumnName("JPVR_FINGERPRINT").IsRequired().HasMaxLength(64).HasColumnType("VARCHAR2(64 CHAR)");
            entity.Property(e => e.ContractId).HasColumnName("JPVR_ID_CONTRACT").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.ContractSchema).HasColumnName("JPVR_CONTRACT_SCHEMA").HasMaxLength(500).HasColumnType("VARCHAR2(500 CHAR)");
            entity.Property(e => e.Note).HasColumnName("JPVR_NOTE").HasMaxLength(1000).HasColumnType("VARCHAR2(1000 CHAR)");
            entity.Property(e => e.ActivatedAt).HasColumnName("JPVR_ACTIVATED_AT").HasColumnType("DATE");
            entity.Property(e => e.ActivatedBy).HasColumnName("JPVR_ACTIVATED_BY").HasMaxLength(60).HasColumnType("VARCHAR2(60 BYTE)");
        });
    }
}
