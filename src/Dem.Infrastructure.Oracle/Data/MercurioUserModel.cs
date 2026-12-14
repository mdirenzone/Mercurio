using Microsoft.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle.Data;

public partial class MercurioDbContext
{
    public DbSet<MrcUtente> Utenti => Set<MrcUtente>();

    public DbSet<MrcRegola> Regole => Set<MrcRegola>();

    public DbSet<MrcUtenteRegola> UtentiRegole => Set<MrcUtenteRegola>();

    public DbSet<MrcUtenteStabilimento> UtentiStabilimenti => Set<MrcUtenteStabilimento>();

    public DbSet<MrcUtenteAttore> UtentiAttori => Set<MrcUtenteAttore>();

    public DbSet<MrcUtenteFlusso> UtentiFlussi => Set<MrcUtenteFlusso>();

    public DbSet<MrcUtenteStabilimentoAttore> UtentiStabilimentiAttori => Set<MrcUtenteStabilimentoAttore>();

    private void MapUserTables(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MrcUtente>(entity =>
        {
            entity.ToTable("MRC_UTENTI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "UTE_");
            entity.Property(e => e.Id).HasColumnName("UTE_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.UserId).HasColumnName("UTE_USERID").IsRequired().HasMaxLength(25).HasColumnType("VARCHAR2(25 CHAR)");
            entity.Property(e => e.Username).HasColumnName("UTE_USERNAME").IsRequired().HasMaxLength(100).HasColumnType("VARCHAR2(100 CHAR)");
            entity.Property(e => e.Password).HasColumnName("UTE_PASSWORD").HasMaxLength(255).HasColumnType("VARCHAR2(255 CHAR)");
            entity.Property(e => e.Email).HasColumnName("UTE_EMAIL").HasMaxLength(200).HasColumnType("VARCHAR2(200 CHAR)");
            entity.Property(e => e.DataCreation).HasColumnName("UTE_DATA_CREATION").HasColumnType("DATE");
            entity.Property(e => e.DataLastUpdatePassword).HasColumnName("UTE_DATA_LAST_UPDATE_PASSWORD").HasColumnType("DATE");
            MapFlag(entity.Property(e => e.PasswordNeverExpires), "UTE_PASSWORD_NEVER_EXPIRES", "0");
            MapFlags(entity, "UTE_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });

        modelBuilder.Entity<MrcRegola>(entity =>
        {
            entity.ToTable("MRC_REGOLE");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "REG_");
            entity.Property(e => e.Id).HasColumnName("REG_ID").HasColumnType("NUMBER(10,0)").ValueGeneratedNever();
            entity.Property(e => e.RuleKey).HasColumnName("REG_RULEKEY").IsRequired().HasMaxLength(25).HasColumnType("VARCHAR2(25 CHAR)");
            entity.Property(e => e.Descrizione).HasColumnName("REG_DESCRIZIONE").IsRequired().HasMaxLength(500).HasColumnType("VARCHAR2(500 CHAR)");
            entity.Property(e => e.ShortDesc).HasColumnName("REG_SHORT_DESC").IsRequired().HasMaxLength(30).HasColumnType("VARCHAR2(30 CHAR)");
            entity.Property(e => e.RuleType).HasColumnName("REG_RULETYPE").IsRequired().HasMaxLength(2).HasColumnType("VARCHAR2(2 CHAR)");
            MapFlag(entity.Property(e => e.Active), "REG_ACTIVE", "1");
        });

        modelBuilder.Entity<MrcUtenteRegola>(entity =>
        {
            entity.ToTable("MRC_UTENTIREGOLE");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "UTEREG_");
            entity.Property(e => e.Id).HasColumnName("UTEREG_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.UserId).HasColumnName("UTEREG_USERID").IsRequired().HasMaxLength(25).HasColumnType("VARCHAR2(25 CHAR)");
            entity.Property(e => e.IdRule).HasColumnName("UTEREG_ID_RULE").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.IdItem).HasColumnName("UTEREG_ID_ITEM").HasColumnType("NUMBER(10,0)");
            MapFlag(entity.Property(e => e.Value), "UTEREG_VALUE", "0");
        });

        modelBuilder.Entity<MrcUtenteStabilimento>(entity => MapAssignment(entity, "MRC_UTENTISTABILIMENTI", "UTESTB_", "UTESTB_ID_PLANT", e => e.IdPlant));
        modelBuilder.Entity<MrcUtenteAttore>(entity => MapAssignment(entity, "MRC_UTENTIATTORI", "UTEATT_", "UTEATT_ID_ACTOR", e => e.IdActor));
        modelBuilder.Entity<MrcUtenteFlusso>(entity => MapAssignment(entity, "MRC_UTENTIFLUSSI", "UTEFLU_", "UTEFLU_ID_FLOW", e => e.IdFlow));

        modelBuilder.Entity<MrcUtenteStabilimentoAttore>(entity =>
        {
            entity.ToTable("MRC_UTENTISTABILIMENTIATTORI");
            entity.HasKey(e => e.Id);
            MapAudit(entity, "UTESTBATT_");
            entity.Property(e => e.Id).HasColumnName("UTESTBATT_ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
            entity.Property(e => e.IdUser).HasColumnName("UTESTBATT_ID_USER").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.UserLogin).HasColumnName("UTESTBATT_USERID").IsRequired().HasMaxLength(25).HasColumnType("VARCHAR2(25 CHAR)");
            entity.Property(e => e.IdPlant).HasColumnName("UTESTBATT_ID_PLANT").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.IdActor).HasColumnName("UTESTBATT_ID_ACTOR").HasColumnType("NUMBER(10,0)");
            entity.Property(e => e.DateCreation).HasColumnName("UTESTBATT_DATE_CREATION").HasColumnType("DATE");
            MapFlags(entity, "UTESTBATT_", e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
        });
    }

    private static void MapAssignment<T>(
        Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> entity,
        string table,
        string prefix,
        string targetColumn,
        System.Linq.Expressions.Expression<Func<T, int>> target)
        where T : class, IUserAssignment
    {
        entity.ToTable(table);
        entity.HasKey(e => e.Id);
        MapAudit(entity, prefix);
        entity.Property(e => e.Id).HasColumnName(prefix + "ID").HasColumnType("NUMBER(10,0)").UseIdentityColumn();
        entity.Property(e => e.IdUser).HasColumnName(prefix + "ID_USER").HasColumnType("NUMBER(10,0)");
        entity.Property(e => e.UserLogin).HasColumnName(prefix + "USERID").IsRequired().HasMaxLength(25).HasColumnType("VARCHAR2(25 CHAR)");
        entity.Property(target).HasColumnName(targetColumn).HasColumnType("NUMBER(10,0)");
        entity.Property(e => e.DateCreation).HasColumnName(prefix + "DATE_CREATION").HasColumnType("DATE");
        MapFlags(entity, prefix, e => e.Active, e => e.Deleted, e => e.Hidden, e => e.IsSystem);
    }
}
