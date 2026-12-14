using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Dem.Infrastructure.Oracle.Data;

[Table("MRC_STABILIMENTI")]
public class MrcStabilimento : IMrcAudit
{
    [Column("STB_DATAINS")]
    public DateTime? DataIns { get; set; }

    [Column("STB_USERINS")]
    public string? UserIns { get; set; }

    [Column("STB_PCINS")]
    public string? PcIns { get; set; }

    [Column("STB_DATAUPD")]
    public DateTime? DataUpd { get; set; }

    [Column("STB_USERUPD")]
    public string? UserUpd { get; set; }

    [Column("STB_PCUPD")]
    public string? PcUpd { get; set; }

    [Column("STB_SEQ")]
    public long? Seq { get; set; }

    [Key]
    [Column("STB_ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("STB_CODE")]
    public string Code { get; set; } = string.Empty;

    [Column("STB_DESCRIPTION")]
    public string Description { get; set; } = string.Empty;

    [Column("STB_PLANT_MASTER_CODE")]
    public string? PlantMasterCode { get; set; }

    [Column("STB_ORDER_VIEW")]
    public int? OrderView { get; set; }

    [Column("STB_ID_COMPANY")]
    public int? IdCompany { get; set; }

    [Column("STB_RX_MAIL")]
    public string? RxMail { get; set; }

    [Column("STB_RX_MAIL_SERVER_POP")]
    public string? RxMailServerPop { get; set; }

    [Column("STB_RX_MAIL_PORT")]
    public string? RxMailPort { get; set; }

    [Column("STB_RX_MAIL_USER_ID")]
    public string? RxMailUserId { get; set; }

    [Column("STB_RX_MAIL_PWD")]
    public string? RxMailPwd { get; set; }

    [Column("STB_TX_MAIL")]
    public string? TxMail { get; set; }

    [Column("STB_TX_MAIL_SERVER_POP")]
    public string? TxMailServerPop { get; set; }

    [Column("STB_TX_MAIL_PORT")]
    public string? TxMailPort { get; set; }

    [Column("STB_TX_MAIL_USER_ID")]
    public string? TxMailUserId { get; set; }

    [Column("STB_TX_MAIL_PWD")]
    public string? TxMailPwd { get; set; }

    [Column("STB_ORACLE_CONNECTION_STRING")]
    public string? OracleConnectionString { get; set; }

    [Column("STB_LOCAL_XML_QUEUE_PATH")]
    public string? LocalXmlQueuePath { get; set; }

    [Column("STB_ACTIVE")]
    public bool? Active { get; set; } = true;

    [Column("STB_DELETED")]
    public bool? Deleted { get; set; } = false;

    [Column("STB_HIDDEN")]
    public bool? Hidden { get; set; } = false;

    [Column("STB_SYSTEM")]
    public bool? IsSystem { get; set; } = false;
}
