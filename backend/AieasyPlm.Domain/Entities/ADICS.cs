using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("ADICS")]
public class ADICS
{
    [Key]
    [Column("Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("DicName")]
    public string DicName { get; set; } = null!;

    [Column("DicClass")]
    public string DicClass { get; set; } = null!;

    [Column("Remark")]
    public string? Remark { get; set; }
}
