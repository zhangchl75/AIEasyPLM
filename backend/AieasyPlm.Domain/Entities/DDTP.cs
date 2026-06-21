using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("DDTP")]
public class DDTP
{
    [Key][Column("FileTypeCode")] public string FileTypeCode { get; set; } = null!;
    [Column("FileTypeCodeName")] public string FileTypeCodeName { get; set; } = null!;
    [Column("OpenSoft")] public string? OpenSoft { get; set; }
    [Column("Suffix")] public string Suffix { get; set; } = null!;
    [Column("TypPic")] public byte[]? TypPic { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
    [Column("TypeFlag")] public bool? TypeFlag { get; set; }
    [Column("useOpenSoft")] public bool? useOpenSoft { get; set; }
    [Column("useSoftFlag")] public bool? useSoftFlag { get; set; }
    [Column("PreviewSoftPath")] public string? PreviewSoftPath { get; set; }
}
