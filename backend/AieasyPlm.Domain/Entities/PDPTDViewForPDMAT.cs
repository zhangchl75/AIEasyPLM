using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

/// <summary>pdptdviewforpdmat = PDPTD + PDMAT + PDMVE + PDDFL + PDDVE</summary>
[Table("pdptdviewforpdmat")]
public class PDPTDViewForPDMAT
{
    // === PDPTD 列 ===
    [Key][Column("Id")] public int Id { get; set; }
    [Column("PDMVEId")] public int? PDMVEId { get; set; }
    [Column("PDDVEId")] public int? PDDVEId { get; set; }
    [Column("PDMATId")] public int? PDMATId { get; set; }
    [Column("PDMATVersion")] public string? PDMATVersion { get; set; }
    [Column("PDDFLId")] public int? PDDFLId { get; set; }
    [Column("PDDFLVersion")] public string? PDDFLVersion { get; set; }
    [Column("PartDocType")] public string? PartDocType { get; set; }
    [Column("DocName")] public string? DocName { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
    // === PDMAT 列 ===
    [Column("ICode")] public string? ICode { get; set; }
    [Column("IName")] public string? IName { get; set; }
    [Column("IType")] public string? IType { get; set; }
    [Column("Owner")] public string? Owner { get; set; }
    [Column("LastVersion")] public string? LastVersion { get; set; }
    [Column("CheckoutStatus")] public bool? CheckoutStatus { get; set; }
    // === PDMVE 列 ===
    [Column("State")] public string? State { get; set; }
    [Column("ThumbnailId")] public int? ThumbnailId { get; set; }
    // === PDDFL 列 ===
    [Column("FileNo")] public string? FileNo { get; set; }
    [Column("FileName")] public string? FileName { get; set; }
    [Column("LastVersionf")] public string? LastVersionf { get; set; }
    [Column("FileClassCode")] public string? FileClassCode { get; set; }
    [Column("Owerf")] public string? Owerf { get; set; }
    [Column("CheckoutStatusf")] public bool? CheckoutStatusf { get; set; }
    // === PDDVE 列 ===
    [Column("Statef")] public string? Statef { get; set; }
    [Column("ThumbnailIdf")] public int? ThumbnailIdf { get; set; }
}
