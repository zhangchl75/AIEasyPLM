using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PDCNT")]
public class PDCNT
{
    [Key][Column("Id")] public int Id { get; set; }
    [Column("EXEName")] public string? EXEName { get; set; }
    [Column("LinesNo")] public string? LinesNo { get; set; }
    [Column("FileType")] public string? FileType { get; set; }
    [Column("FileAttr")] public string? FileAttr { get; set; }
    [Column("FileAttrName")] public string? FileAttrName { get; set; }
    [Column("PartAttr")] public string? PartAttr { get; set; }
    [Column("PartVerAttr")] public string? PartVerAttr { get; set; }
    [Column("DocAttr")] public string? DocAttr { get; set; }
    [Column("OtherAttr")] public string? OtherAttr { get; set; }
    [Column("IsUsed")] public bool IsUsed { get; set; }
    [Column("IsFlag")] public bool IsFlag { get; set; }
    [Column("CodeRule")] public string? CodeRule { get; set; }
    [Column("DefaultValue")] public string? DefaultValue { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
}
