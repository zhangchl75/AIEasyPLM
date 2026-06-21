using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PDDIROBJ")]
public class PDDIROBJ
{
    [Key]
    [Column("Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("PDDIRId")]
    public int? PDDIRId { get; set; }

    [Column("ObjectClass")]
    [MaxLength(255)]
    public string? ObjectClass { get; set; }

    [Column("ObjectId")]
    public int? ObjectId { get; set; }

    [Column("ObjectVersion")]
    [MaxLength(50)]
    public string? ObjectVersion { get; set; }

    [Column("CreateDate")]
    public DateTime? CreateDate { get; set; }

    [Column("Creator")]
    [MaxLength(255)]
    public string? Creator { get; set; }

    [Column("Remark")]
    [MaxLength(255)]
    public string? Remark { get; set; }

    [Column("LinesNo")]
    public int? LinesNo { get; set; }
}
