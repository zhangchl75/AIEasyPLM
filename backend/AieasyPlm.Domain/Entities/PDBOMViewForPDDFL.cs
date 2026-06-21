using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

/// <summary>pdbomviewforpddfl = PDBOM JOIN PDDFL</summary>
[Table("pdbomviewforpddfl")]
public class PDBOMViewForPDDFL
{
    // === PDBOM 列 ===
    [Key][Column("Id")] public int Id { get; set; }
    [Column("PId")] public int? PId { get; set; }
    [Column("ObjectClass")] public string? ObjectClass { get; set; }
    [Column("ObjectId")] public string? ObjectId { get; set; }
    [Column("ObjectVersion")] public string? ObjectVersion { get; set; }
    [Column("Quantity")] public double? Quantity { get; set; }
    [Column("RelativePath")] public string? RelativePath { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
    // === PDDFL 列 ===
    [Column("FileNo")] public string? FileNo { get; set; }
    [Column("FileName")] public string? FileName { get; set; }
    [Column("FileClassCode")] public string? FileClassCode { get; set; }
    [Column("Owner")] public string? Owner { get; set; }
    [Column("LastVersion")] public string? LastVersion { get; set; }
    [Column("CheckoutStatus")] public bool? CheckoutStatus { get; set; }
    [Column("State")] public string? State { get; set; }
    [Column("FileSize")] public int? FileSize { get; set; }
    [Column("ThumbnailId")] public int? ThumbnailId { get; set; }
}
