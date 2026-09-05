using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("chng")]
public class CHNG
{
    [Key]
    [Column("Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("ChangeCode")]
    [MaxLength(255)]
    public string? ChangeCode { get; set; }

    [Column("ChangeName")]
    [MaxLength(255)]
    public string? ChangeName { get; set; }

    [Column("ChangeDesc")]
    [MaxLength(255)]
    public string? ChangeDesc { get; set; }

    [Column("ChangeCauseType")]
    [MaxLength(255)]
    public string? ChangeCauseType { get; set; }

    [Column("ChangeType")]
    [MaxLength(255)]
    public string? ChangeType { get; set; }

    [Column("ChangeLevel")]
    [MaxLength(255)]
    public string? ChangeLevel { get; set; }

    [Column("ChangePerson")]
    [MaxLength(255)]
    public string? ChangePerson { get; set; }

    [Column("DutyPerson")]
    [MaxLength(255)]
    public string? DutyPerson { get; set; }

    [Column("StartDate")]
    public DateTime? StartDate { get; set; }

    [Column("EndDate")]
    public DateTime? EndDate { get; set; }

    [Column("ChangePosition")]
    [MaxLength(255)]
    public string? ChangePosition { get; set; }

    [Column("FlowCode")]
    [MaxLength(255)]
    public string? FlowCode { get; set; }

    [Column("State")]
    [MaxLength(255)]
    public string? State { get; set; }

    [Column("IsComplete")]
    public bool IsComplete { get; set; }

    [Column("Creator")]
    [MaxLength(255)]
    public string? Creator { get; set; }

    [Column("CreateDate")]
    public DateTime? CreateDate { get; set; }

    [Column("Remark")]
    public string? Remark { get; set; }

    [Column("ChangeResult")]
    [MaxLength(255)]
    public string? ChangeResult { get; set; }

    [Column("DirCode")]
    [MaxLength(255)]
    public string? DirCode { get; set; }
}
