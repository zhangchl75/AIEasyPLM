using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("DDCL")]
public class DDCL
{
    [Key][Column("FileClassCode")] public string FileClassCode { get; set; } = null!;
    [Column("FileClassName")] public string? FileClassName { get; set; }
    [Column("FileTypeCode")] public string? FileTypeCode { get; set; }
    [Column("TMCode")] public string? TMCode { get; set; }
    [Column("PreVer")] public string? PreVer { get; set; }
    [Column("StartVer")] public string? StartVer { get; set; }
    [Column("StepSize")] public string? StepSize { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
}
