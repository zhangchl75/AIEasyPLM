using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("aflow")]
public class AFLOW
{
    [Key]
    [Column("Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("FlowName")]
    [MaxLength(255)]
    public string? FlowName { get; set; }

    [Column("FlowCode")]
    [MaxLength(255)]
    public string? FlowCode { get; set; }

    [Column("FlowDesc")]
    [MaxLength(255)]
    public string? FlowDesc { get; set; }

    [Column("FlowClass")]
    [MaxLength(255)]
    public string? FlowClass { get; set; }

    [Column("FlowForm")]
    [MaxLength(255)]
    public string? FlowForm { get; set; }

    [Column("TempleteState")]
    [MaxLength(255)]
    public string? TempleteState { get; set; }

    [Column("IsTemplete")]
    public bool IsTemplete { get; set; }

    [Column("IsPublic")]
    public bool IsPublic { get; set; }

    [Column("IsHaveObject")]
    public bool IsHaveObject { get; set; }

    [Column("FlowState")]
    [MaxLength(255)]
    public string? FlowState { get; set; }

    [Column("ObjectClass")]
    [MaxLength(255)]
    public string? ObjectClass { get; set; }

    [Column("ObjectId")]
    [MaxLength(255)]
    public string? ObjectId { get; set; }

    [Column("Creator")]
    [MaxLength(255)]
    public string? Creator { get; set; }

    [Column("CreateDate")]
    public DateTime? CreateDate { get; set; }

    [Column("Updator")]
    [MaxLength(255)]
    public string? Updator { get; set; }

    [Column("UpdateDate")]
    public DateTime? UpdateDate { get; set; }

    [Column("Remark")]
    [MaxLength(255)]
    public string? Remark { get; set; }
}
