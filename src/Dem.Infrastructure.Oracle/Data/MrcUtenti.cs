using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Dem.Infrastructure.Oracle.Data;

[Table("MRC_UTENTI")]
public class MrcUtente : IMrcAudit
{
    [Column("UTE_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("UTE_USERINS")]
    public string? UserIns { get; set; }

    [Column("UTE_PCINS")]
    public string? PcIns { get; set; }

    [Column("UTE_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("UTE_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("UTE_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("UTE_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("UTE_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("UTE_USERID")]
    public string UserId { get; set; } = string.Empty;

    [Column("UTE_USERNAME")]
    public string Username { get; set; } = string.Empty;

    [Column("UTE_PASSWORD")]
    public string? Password { get; set; }

    [Column("UTE_EMAIL")]
    public string? Email { get; set; }

    [Column("UTE_DATA_CREATION")]
    public DateTime DataCreation { get; set; }

    [Column("UTE_DATA_LAST_UPDATE_PASSWORD")]
    public DateTime? DataLastUpdatePassword { get; set; }

    [Column("UTE_PASSWORD_NEVER_EXPIRES")]
    public bool? PasswordNeverExpires { get; set; }

    [Column("UTE_ACTIVE")]
    public bool? Active { get; set; }

    [Column("UTE_DELETED")]
    public bool? Deleted { get; set; }

    [Column("UTE_SYSTEM")]
    public bool? IsSystem { get; set; }

    [Column("UTE_HIDDEN")]
    public bool? Hidden { get; set; }
}

[Table("MRC_REGOLE")]
public class MrcRegola : IMrcAudit
{
    [Column("REG_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("REG_USERINS")]
    public string? UserIns { get; set; }

    [Column("REG_PCINS")]
    public string? PcIns { get; set; }

    [Column("REG_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("REG_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("REG_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("REG_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("REG_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; }

    [Column("REG_RULEKEY")]
    public string RuleKey { get; set; } = string.Empty;

    [Column("REG_DESCRIZIONE")]
    public string Descrizione { get; set; } = string.Empty;

    [Column("REG_SHORT_DESC")]
    public string ShortDesc { get; set; } = string.Empty;

    [Column("REG_ACTIVE")]
    public bool? Active { get; set; }

    [Column("REG_RULETYPE")]
    public string RuleType { get; set; } = string.Empty;
}

public interface IUserAssignment : IMrcAudit
{
    int Id { get; set; }

    int IdUser { get; set; }

    string UserLogin { get; set; }

    bool? Active { get; set; }

    bool? Deleted { get; set; }

    bool? Hidden { get; set; }

    bool? IsSystem { get; set; }

    DateTime? DateCreation { get; set; }
}

[Table("MRC_UTENTIREGOLE")]
public class MrcUtenteRegola : IMrcAudit
{
    [Column("UTEREG_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("UTEREG_USERINS")]
    public string? UserIns { get; set; }

    [Column("UTEREG_PCINS")]
    public string? PcIns { get; set; }

    [Column("UTEREG_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("UTEREG_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("UTEREG_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("UTEREG_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("UTEREG_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("UTEREG_USERID")]
    public string UserId { get; set; } = string.Empty;

    [Column("UTEREG_ID_RULE")]
    public int IdRule { get; set; }

    [Column("UTEREG_VALUE")]
    public bool? Value { get; set; }

    [Column("UTEREG_ID_ITEM")]
    public int? IdItem { get; set; }
}

[Table("MRC_UTENTISTABILIMENTI")]
public class MrcUtenteStabilimento : IUserAssignment
{
    [Column("UTESTB_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("UTESTB_USERINS")]
    public string? UserIns { get; set; }

    [Column("UTESTB_PCINS")]
    public string? PcIns { get; set; }

    [Column("UTESTB_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("UTESTB_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("UTESTB_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("UTESTB_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("UTESTB_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("UTESTB_ID_USER")]
    public int IdUser { get; set; }

    [Column("UTESTB_USERID")]
    public string UserLogin { get; set; } = string.Empty;

    [Column("UTESTB_ID_PLANT")]
    public int IdPlant { get; set; }

    [Column("UTESTB_DATE_CREATION")]
    public DateTime? DateCreation { get; set; }

    [Column("UTESTB_ACTIVE")]
    public bool? Active { get; set; }

    [Column("UTESTB_DELETED")]
    public bool? Deleted { get; set; }

    [Column("UTESTB_SYSTEM")]
    public bool? IsSystem { get; set; }

    [Column("UTESTB_HIDDEN")]
    public bool? Hidden { get; set; }
}

[Table("MRC_UTENTIATTORI")]
public class MrcUtenteAttore : IUserAssignment
{
    [Column("UTEATT_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("UTEATT_USERINS")]
    public string? UserIns { get; set; }

    [Column("UTEATT_PCINS")]
    public string? PcIns { get; set; }

    [Column("UTEATT_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("UTEATT_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("UTEATT_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("UTEATT_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("UTEATT_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("UTEATT_ID_USER")]
    public int IdUser { get; set; }

    [Column("UTEATT_USERID")]
    public string UserLogin { get; set; } = string.Empty;

    [Column("UTEATT_ID_ACTOR")]
    public int IdActor { get; set; }

    [Column("UTEATT_DATE_CREATION")]
    public DateTime? DateCreation { get; set; }

    [Column("UTEATT_ACTIVE")]
    public bool? Active { get; set; }

    [Column("UTEATT_DELETED")]
    public bool? Deleted { get; set; }

    [Column("UTEATT_SYSTEM")]
    public bool? IsSystem { get; set; }

    [Column("UTEATT_HIDDEN")]
    public bool? Hidden { get; set; }
}

[Table("MRC_UTENTIFLUSSI")]
public class MrcUtenteFlusso : IUserAssignment
{
    [Column("UTEFLU_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("UTEFLU_USERINS")]
    public string? UserIns { get; set; }

    [Column("UTEFLU_PCINS")]
    public string? PcIns { get; set; }

    [Column("UTEFLU_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("UTEFLU_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("UTEFLU_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("UTEFLU_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("UTEFLU_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("UTEFLU_ID_USER")]
    public int IdUser { get; set; }

    [Column("UTEFLU_USERID")]
    public string UserLogin { get; set; } = string.Empty;

    [Column("UTEFLU_ID_FLOW")]
    public int IdFlow { get; set; }

    [Column("UTEFLU_DATE_CREATION")]
    public DateTime? DateCreation { get; set; }

    [Column("UTEFLU_ACTIVE")]
    public bool? Active { get; set; }

    [Column("UTEFLU_DELETED")]
    public bool? Deleted { get; set; }

    [Column("UTEFLU_SYSTEM")]
    public bool? IsSystem { get; set; }

    [Column("UTEFLU_HIDDEN")]
    public bool? Hidden { get; set; }
}

[Table("MRC_UTENTISTABILIMENTIATTORI")]
public class MrcUtenteStabilimentoAttore : IUserAssignment
{
    [Column("UTESTBATT_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("UTESTBATT_USERINS")]
    public string? UserIns { get; set; }

    [Column("UTESTBATT_PCINS")]
    public string? PcIns { get; set; }

    [Column("UTESTBATT_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("UTESTBATT_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("UTESTBATT_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("UTESTBATT_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("UTESTBATT_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("UTESTBATT_ID_USER")]
    public int IdUser { get; set; }

    [Column("UTESTBATT_USERID")]
    public string UserLogin { get; set; } = string.Empty;

    [Column("UTESTBATT_ID_PLANT")]
    public int IdPlant { get; set; }

    [Column("UTESTBATT_ID_ACTOR")]
    public int IdActor { get; set; }

    [Column("UTESTBATT_DATE_CREATION")]
    public DateTime? DateCreation { get; set; }

    [Column("UTESTBATT_ACTIVE")]
    public bool? Active { get; set; }

    [Column("UTESTBATT_DELETED")]
    public bool? Deleted { get; set; }

    [Column("UTESTBATT_SYSTEM")]
    public bool? IsSystem { get; set; }

    [Column("UTESTBATT_HIDDEN")]
    public bool? Hidden { get; set; }
}
