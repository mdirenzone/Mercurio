using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Dem.Infrastructure.Oracle.Data;

[Table("MRC_ATTORI")]
public class MrcAttore : IMrcAudit
{
    [Column("ATT_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("ATT_USERINS")]
    public string? UserIns { get; set; }

    [Column("ATT_PCINS")]
    public string? PcIns { get; set; }

    [Column("ATT_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("ATT_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("ATT_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("ATT_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("ATT_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("ATT_ACTGUID")]
    public Guid ActGuid { get; set; } = Guid.NewGuid();

    [Column("ATT_CODE")]
    public string Code { get; set; } = string.Empty;

    [Column("ATT_ID_COMPANY")]
    public int? IdCompany { get; set; }

    [Column("ATT_DESCRIPTION")]
    public string Description { get; set; } = string.Empty;

    [Column("ATT_USER_UPD")]
    public int? UserUpdId { get; set; }

    [Column("ATT_LAST_UPD")]
    public DateTime LastUpd { get; set; }

    [Column("ATT_ACTIVE")]
    public bool? Active { get; set; } = true;

    [Column("ATT_DELETED")]
    public bool? Deleted { get; set; } = false;

    [Column("ATT_HIDDEN")]
    public bool? Hidden { get; set; } = false;

    [Column("ATT_SYSTEM")]
    public bool? IsSystem { get; set; } = false;
}
