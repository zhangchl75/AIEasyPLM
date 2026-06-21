using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("ADIC")]
public class ADIC
{
    [Key]
    [Column("DicCode")]
    public string DicCode { get; set; } = null!;

    [Column("DicName")] public string? DicName { get; set; }
    [Column("ShortCode")] public string? ShortCode { get; set; }
    [Column("EnName")] public string? EnName { get; set; }
    [Column("IsDefault")] public bool? IsDefault { get; set; }
    [Column("DicClass")] public string? DicClass { get; set; }
    [Column("DicClassName")] public string? DicClassName { get; set; }
    [Column("IsUse")] public bool? IsUse { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
    [Column("IsSystem")] public bool? IsSystem { get; set; }
    [Column("LinesNo")] public string? LinesNo { get; set; }
    [Column("Remarks")] public string? Remarks { get; set; }
    [Column("BackColor")] public string? BackColor { get; set; }
}
