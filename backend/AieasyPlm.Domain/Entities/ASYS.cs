using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("ASYS")]
public class ASYS
{
    [Key]
    [Column("ID")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int ID { get; set; }

    [Column("LinesNo")]
    public int? LinesNo { get; set; }

    [Column("SortNo")]
    public int? SortNo { get; set; }

    [Column("CateCode")]
    [MaxLength(100)]
    public string? CateCode { get; set; }

    [Column("GroupName")]
    [MaxLength(50)]
    public string? GroupName { get; set; }

    [Column("FKey")]
    [MaxLength(100)]
    public string? FKey { get; set; }

    [Column("FKeyName")]
    [MaxLength(255)]
    public string? FKeyName { get; set; }

    [Column("FValue")]
    [MaxLength(255)]
    public string? FValue { get; set; }

    [Column("isRead")]
    public bool? IsRead { get; set; }

    [Column("IsCheck")]
    public bool? IsCheck { get; set; }

    [Column("fDesc")]
    [MaxLength(100)]
    public string? FDesc { get; set; }

    [Column("IsVisible")]
    public bool? IsVisible { get; set; }
}
