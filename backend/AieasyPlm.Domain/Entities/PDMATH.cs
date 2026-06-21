using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PDMATH")]
public class PDMATH
{
    [Key][Column("Id")] public int Id { get; set; }
    [Column("AthClass")] public string? AthClass { get; set; }
    [Column("AthDesc")] public string? AthDesc { get; set; }
    [Column("ObjectId")] public int? ObjectId { get; set; }
    [Column("ObjectClass")] public string? ObjectClass { get; set; }
    [Column("FileName")] public string? FileName { get; set; }
    [Column("FileContent")] public byte[]? FileContent { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("CreateDate")] public string? CreateDate { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
}
