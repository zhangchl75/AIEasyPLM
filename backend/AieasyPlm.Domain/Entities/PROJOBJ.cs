using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PROJOBJ")]
public class PROJOBJ
{
    [Key]
    [Column("Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("PROJId")]
    public int PROJId { get; set; }

    [Column("ObjectClass")]
    [MaxLength(255)]
    public string? ObjectClass { get; set; }

    [Column("ObjectId")]
    [MaxLength(255)]
    public string? ObjectId { get; set; }

    [Column("ObjectVer")]
    [MaxLength(255)]
    public string? ObjectVer { get; set; }

    [Column("ObjectDirId")]
    public int? ObjectDirId { get; set; }

    [Column("ObjectDesc")]
    [MaxLength(255)]
    public string? ObjectDesc { get; set; }

    [Column("ResultState")]
    [MaxLength(255)]
    public string? ResultState { get; set; }

    [Column("Creator")]
    [MaxLength(255)]
    public string? Creator { get; set; }

    [Column("CreateDate")]
    public DateTime? CreateDate { get; set; }

    [Column("Remark")]
    [MaxLength(255)]
    public string? Remark { get; set; }
}
