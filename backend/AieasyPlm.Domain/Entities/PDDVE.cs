using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PDDVE")]
public class PDDVE
{
    [Key][Column("Id")][DatabaseGenerated(DatabaseGeneratedOption.Identity)] public int Id { get; set; }
    [Column("PDDFLId")] public int? PDDFLId { get; set; }
    [Column("Version")] public string? Version { get; set; }
    [Column("FileName")] public string? FileName { get; set; }
    [Column("State")] public string? State { get; set; }
    [Column("LastWriteTime")] public DateTime? LastWriteTime { get; set; }
    [Column("FileContent")] public byte[]? FileContent { get; set; }
    [Column("FileSize")] public int? FileSize { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
    [Column("ThumbnailId")] public int? ThumbnailId { get; set; }
    [Column("C1")] public string? C1 { get; set; }
    [Column("C2")] public string? C2 { get; set; }
    [Column("C3")] public string? C3 { get; set; }
    [Column("C4")] public string? C4 { get; set; }
    [Column("C5")] public string? C5 { get; set; }
    [Column("C6")] public string? C6 { get; set; }
    [Column("C7")] public string? C7 { get; set; }
    [Column("C8")] public string? C8 { get; set; }
    [Column("C9")] public string? C9 { get; set; }
}
