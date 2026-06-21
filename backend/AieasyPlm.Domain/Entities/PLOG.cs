using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

/// <summary>操作日志主表</summary>
[Table("PLOG")]
public class PLOG
{
    [Key][Column("Id")][DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    [Column("Account")][MaxLength(255)] public string? Account { get; set; }
    [Column("OperationTime")] public DateTime? OperationTime { get; set; }
    [Column("OperationType")][MaxLength(255)] public string? OperationType { get; set; }
    [Column("OperationDesc")] public string? OperationDesc { get; set; }
    [Column("OperationObject")] public string? OperationObject { get; set; }
    [Column("ObjectClass")][MaxLength(255)] public string? ObjectClass { get; set; }
    [Column("ComputerName")][MaxLength(255)] public string? ComputerName { get; set; }
    [Column("IPAdress")][MaxLength(255)] public string? IPAdress { get; set; }
    [Column("MACAdress")][MaxLength(255)] public string? MACAdress { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
}
