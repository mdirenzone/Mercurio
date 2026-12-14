using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Dem.Infrastructure.Oracle.Data;

[Table("MRC_ATTORISTABILIMENTI")]
public class MrcAttoreStabilimento : IMrcAudit
{
    [Column("ATTSTB_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("ATTSTB_USERINS")]
    public string? UserIns { get; set; }

    [Column("ATTSTB_PCINS")]
    public string? PcIns { get; set; }

    [Column("ATTSTB_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("ATTSTB_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("ATTSTB_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("ATTSTB_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("ATTSTB_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("ATTSTB_ID_ACTOR")]
    public int IdActor { get; set; }

    [Column("ATTSTB_ID_PLANT")]
    public int? IdPlant { get; set; }

    [Column("ATTSTB_LAST_UPD")]
    public DateTime LastUpd { get; set; }

    [Column("ATTSTB_USER_UPD")]
    public int? UserUpdId { get; set; }

    [Column("ATTSTB_ACTIVE")]
    public bool? Active { get; set; } = true;

    [Column("ATTSTB_DELETED")]
    public bool? Deleted { get; set; } = false;

    [Column("ATTSTB_HIDDEN")]
    public bool? Hidden { get; set; } = false;

    [Column("ATTSTB_SYSTEM")]
    public bool? IsSystem { get; set; } = false;
}
