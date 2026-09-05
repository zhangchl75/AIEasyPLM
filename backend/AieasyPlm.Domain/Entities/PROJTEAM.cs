using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PROJTEAM")]
public class PROJTEAM
{
    [Key]
    [Column("Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("PROJId")]
    public int PROJId { get; set; }

    [Column("Account")]
    [MaxLength(255)]
    public string? Account { get; set; }

    [Column("ProjectRole")]
    [MaxLength(255)]
    public string? ProjectRole { get; set; }

    [Column("CreateDate")]
    public DateTime? CreateDate { get; set; }

    [Column("Creator")]
    [MaxLength(255)]
    public string? Creator { get; set; }

    [Column("Remak")]
    [MaxLength(255)]
    public string? Remak { get; set; }
}
