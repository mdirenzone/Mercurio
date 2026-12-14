using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Dem.Infrastructure.Oracle.Data;

[Table("MRC_COMPAGNIE")]
public class MrcCompagnia : IMrcAudit
{
    [Column("CMP_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("CMP_USERINS")]
    public string? UserIns { get; set; }

    [Column("CMP_PCINS")]
    public string? PcIns { get; set; }

    [Column("CMP_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("CMP_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("CMP_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("CMP_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("CMP_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("CMP_CODE")]
    public string Code { get; set; } = string.Empty;

    [Column("CMP_DESCRIPTION")]
    public string Description { get; set; } = string.Empty;

    [Column("CMP_ACTIVE")]
    public bool? Active { get; set; } = true;

    [Column("CMP_DELETED")]
    public bool? Deleted { get; set; } = false;

    [Column("CMP_HIDDEN")]
    public bool? Hidden { get; set; } = false;

    [Column("CMP_SYSTEM")]
    public bool? IsSystem { get; set; } = false;
}
