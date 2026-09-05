using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PSND")]
public class PSND
{
    [Key][Column("Id")][DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("SendCode")][MaxLength(255)] public string? SendCode { get; set; }
    [Column("SendName")][MaxLength(255)] public string? SendName { get; set; }
    [Column("SendDesc")][MaxLength(255)] public string? SendDesc { get; set; }
    [Column("ObjectCode")][MaxLength(255)] public string? ObjectCode { get; set; }
    [Column("ProductionCode")][MaxLength(255)] public string? ProductionCode { get; set; }
    [Column("TaskCode")][MaxLength(255)] public string? TaskCode { get; set; }
    [Column("Sender")][MaxLength(255)] public string? Sender { get; set; }
    [Column("SendDate")] public DateTime? SendDate { get; set; }
    [Column("Receiver")][MaxLength(255)] public string? Receiver { get; set; }
    [Column("ReceiveDepart")][MaxLength(255)] public string? ReceiveDepart { get; set; }
    [Column("ReceiveDate")] public DateTime? ReceiveDate { get; set; }
    [Column("Indate")] public DateTime? Indate { get; set; }
    [Column("FlowCode")][MaxLength(255)] public string? FlowCode { get; set; }
    [Column("State")][MaxLength(255)] public string? State { get; set; }
    [Column("DirCode")][MaxLength(255)] public string? DirCode { get; set; }
    [Column("SendLevel")][MaxLength(255)] public string? SendLevel { get; set; }
    [Column("Creator")][MaxLength(255)] public string? Creator { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("Remark")][MaxLength(255)] public string? Remark { get; set; }
}
