using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Dem.Infrastructure.Oracle.Data;

[Table("MRC_TIPIDOCUMENTO")]
public class MrcTipoDocumento : IMrcAudit
{
    [Column("TDOC_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("TDOC_USERINS")]
    public string? UserIns { get; set; }

    [Column("TDOC_PCINS")]
    public string? PcIns { get; set; }

    [Column("TDOC_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("TDOC_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("TDOC_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("TDOC_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("TDOC_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("TDOC_CODE")]
    public string Code { get; set; } = string.Empty;

    [Column("TDOC_DESCRIPTION")]
    public string Description { get; set; } = string.Empty;

    [Column("TDOC_ID_CATEGORY")]
    public int IdCategory { get; set; }

    [Column("TDOC_ACTIVE")]
    public bool? Active { get; set; } = true;

    [Column("TDOC_DELETED")]
    public bool? Deleted { get; set; } = false;

    [Column("TDOC_HIDDEN")]
    public bool? Hidden { get; set; } = false;

    [Column("TDOC_SYSTEM")]
    public bool? IsSystem { get; set; } = false;
}
