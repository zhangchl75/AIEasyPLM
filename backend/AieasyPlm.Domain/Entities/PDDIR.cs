using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PDDIR")]
public class PDDIR
{
    [Key]
    [Column("Id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("DirCode")]
    [MaxLength(255)]
    public string? DirCode { get; set; }

    [Column("DirName")]
    [MaxLength(255)]
    public string DirName { get; set; } = null!;

    [Column("Description")]
    [MaxLength(255)]
    public string? Description { get; set; }

    [Column("PId")]
    public int? PId { get; set; }

    [Column("CreateDate")]
    public DateTime? CreateDate { get; set; }

    [Column("Creator")]
    [MaxLength(255)]
    public string? Creator { get; set; }

    [Column("UpdateDate")]
    public DateTime? UpdateDate { get; set; }

    [Column("Updator")]
    [MaxLength(255)]
    public string? Updator { get; set; }

    [Column("Owner")]
    [MaxLength(255)]
    public string? Owner { get; set; }

    [Column("IsSystem")]
    public bool IsSystem { get; set; }

    [Column("FolderType")]
    [MaxLength(255)]
    public string? FolderType { get; set; }

    [Column("Remark")]
    [MaxLength(255)]
    public string? Remark { get; set; }
}
