using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("HDEP")]
public class HDEP
{
    [Key][Column("DepNo")] public string DepNo { get; set; } = null!;
    [Column("DepName")] public string? DepName { get; set; }
    [Column("State")] public string? State { get; set; }
    [Column("CreateTime")] public DateTime? CreateTime { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("PNo")] public string? PNo { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
}
