using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

/// <summary>操作日志对象明细表</summary>
[Table("PLOGOBJ")]
public class PLOGOBJ
{
    [Key][Column("Id")][DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    [Column("LogId")] public int? LogId { get; set; }
    [Column("ObjectId")] public int? ObjectId { get; set; }
    [Column("ObjectClass")][MaxLength(255)] public string? ObjectClass { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
}
