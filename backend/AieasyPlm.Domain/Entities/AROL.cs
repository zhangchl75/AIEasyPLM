using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("AROL")]
public class AROL
{
    [Key]
    [Column("RoleCode")]
    [MaxLength(255)]
    public string RoleCode { get; set; } = null!;

    [Column("RoleName")]
    [MaxLength(255)]
    public string RoleName { get; set; } = null!;

    [Column("RoleDesc")]
    [MaxLength(255)]
    public string? RoleDesc { get; set; }

    [Column("RoleGroup")]
    [MaxLength(255)]
    public string? RoleGroup { get; set; }

    [Column("Creator")]
    [MaxLength(255)]
    public string? Creator { get; set; }

    [Column("State")]
    [MaxLength(255)]
    public string? State { get; set; } = "1";

    [Column("RType")]
    [MaxLength(255)]
    public string? RType { get; set; } = "1";

    [Column("CreateDate")]
    public DateTime? CreateDate { get; set; }

    [Column("Remark")]
    [MaxLength(255)]
    public string? Remark { get; set; }
}
