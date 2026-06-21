using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PDMVE")]
public class PDMVE
{
    [Key][Column("Id")][DatabaseGenerated(DatabaseGeneratedOption.Identity)] public int Id { get; set; }
    [Column("PDMATId")] public int? PDMATId { get; set; }
    [Column("Version")] public string? Version { get; set; }
    [Column("State")] public string? State { get; set; }
    [Column("UnitCode")] public string? UnitCode { get; set; }
    [Column("GetType")] public new string? GetType { get; set; }
    [Column("QulityCode")] public string? QulityCode { get; set; }
    [Column("GW")] public string? GW { get; set; }
    [Column("NW")] public string? NW { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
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
