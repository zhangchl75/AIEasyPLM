using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("auth")]
public class AUTH
{
    [Key]
    [Column("AuthCode")]
    [MaxLength(45)]
    public string AuthCode { get; set; } = null!;

    [Column("AuthName")]
    [MaxLength(45)]
    public string AuthName { get; set; } = null!;

    [Column("MenuName")]
    [MaxLength(45)]
    public string? MenuName { get; set; }

    [Column("AuthType")]
    [MaxLength(45)]
    public string? AuthType { get; set; }

    [Column("State")]
    public bool? State { get; set; }

    [Column("Remark")]
    [MaxLength(45)]
    public string? Remark { get; set; }
}
