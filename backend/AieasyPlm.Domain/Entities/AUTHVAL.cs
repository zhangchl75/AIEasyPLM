using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("authval")]
public class AUTHVAL
{
    [Key]
    [Column("Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("AuthCode")]
    [MaxLength(45)]
    public string AuthCode { get; set; } = null!;

    [Column("Account")]
    [MaxLength(45)]
    public string Account { get; set; } = null!;

    [Column("IsUser")]
    public bool? IsUser { get; set; }

    [Column("StartTime")]
    public DateTime? StartTime { get; set; }

    [Column("EndTime")]
    public DateTime? EndTime { get; set; }

    [Column("AuthObj")]
    [MaxLength(45)]
    public string? AuthObj { get; set; }

    [Column("AuthObjClass")]
    [MaxLength(45)]
    public string? AuthObjClass { get; set; }

    [Column("Creator")]
    [MaxLength(45)]
    public string? Creator { get; set; }

    [Column("CreateDate")]
    public DateTime? CreateDate { get; set; }

    [Column("Remark")]
    [MaxLength(45)]
    public string? Remark { get; set; }
}
