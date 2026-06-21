using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PDBOM")]
public class PDBOM
{
    [Key][Column("Id")][DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("PId")] public int? PId { get; set; }

    [Column("ObjectClass")][MaxLength(45)] public string? ObjectClass { get; set; }

    [Column("ObjectId")][MaxLength(255)] public string? ObjectId { get; set; }

    [Column("ObjectVersion")][MaxLength(45)] public string? ObjectVersion { get; set; }

    [Column("Quantity")] public double? Quantity { get; set; }

    [Column("RelativePath")][MaxLength(255)] public string? RelativePath { get; set; }

    [Column("CreateDate")] public DateTime? CreateDate { get; set; }

    [Column("Creator")][MaxLength(255)] public string? Creator { get; set; }

    [Column("Remark")][MaxLength(255)] public string? Remark { get; set; }
}
