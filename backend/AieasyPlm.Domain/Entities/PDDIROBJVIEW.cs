using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PDDIROBJVIEW")]
public class PDDIROBJVIEW
{
    [Key]
    [Column("Id")]
    public int Id { get; set; }

    [Column("PDDIRId")]
    public int? PDDIRId { get; set; }

    [Column("ObjectClass")]
    [MaxLength(255)]
    public string? ObjectClass { get; set; }

    [Column("ObjectId")]
    public int? ObjectId { get; set; }

    [Column("ObjectVersion")]
    [MaxLength(50)]
    public string? ObjectVersion { get; set; }

    [Column("LinesNo")]
    public int? LinesNo { get; set; }

    [Column("Remark")]
    [MaxLength(255)]
    public string? Remark { get; set; }

    [Column("ObjectCode")]
    [MaxLength(255)]
    public string? ObjectCode { get; set; }

    [Column("ObjectName")]
    [MaxLength(255)]
    public string? ObjectName { get; set; }

    [Column("ObjectType")]
    [MaxLength(255)]
    public string? ObjectType { get; set; }

    [Column("ObjectDirCode")]
    [MaxLength(255)]
    public string? ObjectDirCode { get; set; }

    [Column("Owner")]
    [MaxLength(255)]
    public string? Owner { get; set; }

    [Column("LastVersion")]
    [MaxLength(50)]
    public string? LastVersion { get; set; }

    [Column("CreateDate")]
    public DateTime? CreateDate { get; set; }

    [Column("Creator")]
    [MaxLength(255)]
    public string? Creator { get; set; }

    [Column("UpdateDate")]
    public DateTime? UpdateDate { get; set; }

    [Column("Updator")]
    [MaxLength(255)]
    public string? Updator { get; set; }

    [Column("CheckoutStatus")]
    public bool? CheckoutStatus { get; set; }

    [Column("State")]
    [MaxLength(255)]
    public string? State { get; set; }

    [Column("ObjectRemark")]
    [MaxLength(255)]
    public string? ObjectRemark { get; set; }
}
