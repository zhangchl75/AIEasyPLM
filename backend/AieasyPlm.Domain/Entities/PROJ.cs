using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PROJ")]
public class PROJ
{
    [Key]
    [Column("Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("ProjectCode")]
    [MaxLength(255)]
    public string? ProjectCode { get; set; }

    [Column("ProjectName")]
    [MaxLength(255)]
    public string? ProjectName { get; set; }

    [Column("ProjectDesc")]
    [MaxLength(255)]
    public string? ProjectDesc { get; set; }

    [Column("ProjectPreson")]
    [MaxLength(255)]
    public string? ProjectPreson { get; set; }

    [Column("ProjectLevel")]
    [MaxLength(255)]
    public string? ProjectLevel { get; set; }

    [Column("ProjectRisk")]
    [MaxLength(255)]
    public string? ProjectRisk { get; set; }

    [Column("ProjectClass")]
    [MaxLength(255)]
    public string? ProjectClass { get; set; }

    [Column("ProjectSchedule")]
    [MaxLength(255)]
    public string? ProjectSchedule { get; set; }

    [Column("State")]
    [MaxLength(255)]
    public string? State { get; set; }

    [Column("FlowCode")]
    [MaxLength(255)]
    public string? FlowCode { get; set; }

    [Column("ProjectCost")]
    public float? ProjectCost { get; set; }

    [Column("ManHour")]
    public float? ManHour { get; set; }

    [Column("PlanStartDate")]
    public DateTime? PlanStartDate { get; set; }

    [Column("PlanCompleteDate")]
    public DateTime? PlanCompleteDate { get; set; }

    [Column("RealyCompleteDate")]
    public DateTime? RealyCompleteDate { get; set; }

    [Column("IsColse")]
    public bool? IsColse { get; set; }

    [Column("FromObject")]
    [MaxLength(255)]
    public string? FromObject { get; set; }

    [Column("FromId")]
    [MaxLength(255)]
    public string? FromId { get; set; }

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

    [Column("Remark")]
    [MaxLength(255)]
    public string? Remark { get; set; }
}
