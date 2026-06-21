using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PTASKRPT")]
public class PTASKRPT
{
    [Key][Column("Id")] public int Id { get; set; }
    [Column("TaskId")] public int TaskId { get; set; }
    [Column("ReportDesc")] public string? ReportDesc { get; set; }
    [Column("ReportProcess")] public string? ReportProcess { get; set; }
    [Column("ReportDate")] public DateTime? ReportDate { get; set; }
    [Column("Reporter")] public string? Reporter { get; set; }
    [Column("ToReporter")] public string? ToReporter { get; set; }
    [Column("IsRead")] public bool? IsRead { get; set; }
    [Column("ReadDate")] public DateTime? ReadDate { get; set; }
    [Column("IsComplete")] public bool? IsComplete { get; set; }
    [Column("Attchment")] public byte[]? Attchment { get; set; }
    [Column("PDMFileId")] public string? PDMFileId { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
    [Column("UDef1")] public string? UDef1 { get; set; }
    [Column("UDef2")] public string? UDef2 { get; set; }
    [Column("UDef3")] public string? UDef3 { get; set; }
    [Column("UDef4")] public string? UDef4 { get; set; }
    [Column("UDef5")] public string? UDef5 { get; set; }
}
