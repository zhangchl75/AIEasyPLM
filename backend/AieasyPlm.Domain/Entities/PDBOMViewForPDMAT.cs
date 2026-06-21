using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

/// <summary>pdbomviewforpdmat = PDBOM JOIN PDMAT</summary>
[Table("pdbomviewforpdmat")]
public class PDBOMViewForPDMAT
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
    // === PDMAT 列 ===
    [Column("ICode")] public string? ICode { get; set; }
    [Column("IName")] public string? IName { get; set; }
    [Column("IType")] public string? IType { get; set; }
    [Column("Owner")] public string? Owner { get; set; }
    [Column("LastVersion")] public string? LastVersion { get; set; }
    [Column("CheckoutStatus")] public bool? CheckoutStatus { get; set; }
    [Column("State")] public string? State { get; set; }
    [Column("UnitCode")] public string? UnitCode { get; set; }
    [Column("GetType")] public new string? GetType { get; set; }
    [Column("QulityCode")] public string? QulityCode { get; set; }
    [Column("GW")] public string? GW { get; set; }
    [Column("NW")] public string? NW { get; set; }
    [Column("ThumbnailId")] public int? ThumbnailId { get; set; }
}
