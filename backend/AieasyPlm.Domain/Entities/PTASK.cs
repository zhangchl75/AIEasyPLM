using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PTASK")]
public class PTASK
{
    [Key][Column("Id")] public int Id { get; set; }
    [Column("PId")] public int? PId { get; set; }
    [Column("TaskCode")] public string? TaskCode { get; set; }
    [Column("TaskName")] public string? TaskName { get; set; }
    [Column("TaskDesc")] public string? TaskDesc { get; set; }
    [Column("TaskClass")] public string? TaskClass { get; set; }
    [Column("TaskLevel")] public string? TaskLevel { get; set; }
    [Column("FromClass")] public string? FromClass { get; set; }
    [Column("FromId")] public string? FromId { get; set; }
    [Column("ObjectCode")] public string? ObjectCode { get; set; }
    [Column("ProductionCode")] public string? ProductionCode { get; set; }
    [Column("DeliverablePosition")] public string? DeliverablePosition { get; set; }
    [Column("DeliverableCalss")] public string? DeliverableCalss { get; set; }
    [Column("Sender")] public string? Sender { get; set; }
    [Column("SenderDate")] public DateTime? SenderDate { get; set; }
    [Column("Receiver")] public string? Receiver { get; set; }
    [Column("ReceivedDate")] public DateTime? ReceivedDate { get; set; }
    [Column("ToReporter")] public string? ToReporter { get; set; }
    [Column("LastReportDate")] public DateTime? LastReportDate { get; set; }
    [Column("ProcessDesc")] public string? ProcessDesc { get; set; }
    [Column("State")] public string? State { get; set; }
    [Column("SetStartDate")] public DateTime? SetStartDate { get; set; }
    [Column("SetCompleteDate")] public DateTime? SetCompleteDate { get; set; }
    [Column("RealyCompleteDate")] public DateTime? RealyCompleteDate { get; set; }
    [Column("IsComplete")] public bool? IsComplete { get; set; }
    [Column("PDMFileId")] public string? PDMFileId { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("WBS")] public string? WBS { get; set; }
    [Column("BeforeTask")] public int? BeforeTask { get; set; }
    [Column("AfterTask")] public int? AfterTask { get; set; }
    [Column("ManHour")] public double? ManHour { get; set; }
    [Column("TaskCost")] public double? TaskCost { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
    [Column("UDef1")] public string? UDef1 { get; set; }
    [Column("UDef2")] public string? UDef2 { get; set; }
    [Column("UDef3")] public string? UDef3 { get; set; }
    [Column("UDef4")] public string? UDef4 { get; set; }
    [Column("UDef5")] public string? UDef5 { get; set; }
    [Column("UDef6")] public string? UDef6 { get; set; }
    [Column("UDef7")] public string? UDef7 { get; set; }
    [Column("UDef8")] public string? UDef8 { get; set; }
    [Column("UDef9")] public string? UDef9 { get; set; }
    [Column("Milestone")] public string? Milestone { get; set; }
}
