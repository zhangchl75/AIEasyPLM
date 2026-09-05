using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("aflown")]
public class AFLOWN
{
    [Key]
    [Column("Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("FlowId")]
    public int? FlowId { get; set; }

    [Column("FNodeNo")]
    public int? FNodeNo { get; set; }

    [Column("FNodeName")]
    [MaxLength(255)]
    public string? FNodeName { get; set; }

    [Column("Checker")]
    [MaxLength(255)]
    public string? Checker { get; set; }

    [Column("CheckRole")]
    [MaxLength(255)]
    public string? CheckRole { get; set; }

    [Column("RealyChecker")]
    [MaxLength(255)]
    public string? RealyChecker { get; set; }

    [Column("IsCanSelect")]
    public bool IsCanSelect { get; set; }

    [Column("CheckerResult")]
    [MaxLength(255)]
    public string? CheckerResult { get; set; }

    [Column("CheckerDesc")]
    public string? CheckerDesc { get; set; }

    [Column("CheckDate")]
    public DateTime? CheckDate { get; set; }

    [Column("HaveTask")]
    public bool HaveTask { get; set; }

    [Column("FNodeEvent")]
    [MaxLength(255)]
    public string? FNodeEvent { get; set; }

    [Column("FNodeTask")]
    public int? FNodeTask { get; set; }

    [Column("FNodeState")]
    [MaxLength(255)]
    public string FNodeState { get; set; } = "0";

    [Column("Creator")]
    [MaxLength(255)]
    public string? Creator { get; set; }

    [Column("CreateDate")]
    public DateTime? CreateDate { get; set; }

    [Column("Remark")]
    [MaxLength(255)]
    public string? Remark { get; set; }
}
