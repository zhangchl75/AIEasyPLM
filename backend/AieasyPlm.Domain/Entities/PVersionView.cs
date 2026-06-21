using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

/// <summary>pversionview = PDMVE+PDMAT UNION PDDVE+PDDFL 版本历史视图</summary>
[Table("pversionview")]
public class PVersionView
{
    [Column("ObjectCode")][MaxLength(255)] public string? ObjectCode { get; set; }
    [Column("ObjectName")][MaxLength(255)] public string? ObjectName { get; set; }
    [Column("CheckoutStatus")] public bool? CheckoutStatus { get; set; }
    [Column("ObjectClass")][MaxLength(255)] public string? ObjectClass { get; set; }
    [Column("ObjectId")] public int? ObjectId { get; set; }
    [Column("Version")][MaxLength(50)] public string? Version { get; set; }
    [Column("State")][MaxLength(255)] public string? State { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("Creator")][MaxLength(255)] public string? Creator { get; set; }
    [Column("ThumbnailId")] public int? ThumbnailId { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
}
