using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PDDFL")]
public class PDDFL
{
    [Key][Column("Id")][DatabaseGenerated(DatabaseGeneratedOption.Identity)] public int Id { get; set; }
    [Column("FileNo")] public string? FileNo { get; set; }
    [Column("FileName")] public string? FileName { get; set; }
    [Column("LastVersion")] public string? LastVersion { get; set; }
    [Column("FileClassCode")] public string? FileClassCode { get; set; }
    [Column("CheckoutStatus")] public bool? CheckoutStatus { get; set; }
    [Column("ICode")] public string? ICode { get; set; }
    [Column("DirCode")] public string? DirCode { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("UpdateDate")] public DateTime? UpdateDate { get; set; }
    [Column("Updator")] public string? Updator { get; set; }
    [Column("Owner")] public string? Owner { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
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
