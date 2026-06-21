using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PDMWORK")]
public class PDMWORK
{
    [Key][Column("Id")] public int Id { get; set; }
    [Column("ObjectId")] public int? ObjectId { get; set; }
    [Column("ObjectVer")] public string? ObjectVer { get; set; }
    [Column("WorkName")] public string? WorkName { get; set; }
    [Column("WorkDir")] public string? WorkDir { get; set; }
    [Column("ObjectClass")] public string? ObjectClass { get; set; }
    [Column("DocumentClass")] public string? DocumentClass { get; set; }
    [Column("PartClass")] public string? PartClass { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("Owner")] public string? Owner { get; set; }
    [Column("State")] public string? State { get; set; }
    [Column("StorePosition")] public string? StorePosition { get; set; }
    [Column("WorkPosition")] public string? WorkPosition { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
}
