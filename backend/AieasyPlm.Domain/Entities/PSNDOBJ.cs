using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PSNDOBJ")]
public class PSNDOBJ
{
    [Key][Column("Id")][DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("PSNDId")] public int? PSNDId { get; set; }
    [Column("ObjectClass")][MaxLength(255)] public string? ObjectClass { get; set; }
    [Column("ObjectId")][MaxLength(255)] public string? ObjectId { get; set; }
    [Column("ObjectVer")][MaxLength(255)] public string? ObjectVer { get; set; }
    [Column("ObjectDirId")] public int? ObjectDirId { get; set; }
    [Column("Creator")][MaxLength(255)] public string? Creator { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("Remark")][MaxLength(255)] public string? Remark { get; set; }
}
