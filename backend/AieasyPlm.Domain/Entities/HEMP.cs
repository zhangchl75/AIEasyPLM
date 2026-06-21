using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("HEMP")]
public class HEMP
{
    [Key][Column("EmpNo")] public string EmpNo { get; set; } = null!;
    [Column("EmpName")] public string? EmpName { get; set; }
    [Column("EnName")] public string? EnName { get; set; }
    [Column("Sex")] public string? Sex { get; set; }
    [Column("DepNo")] public string? DepNo { get; set; }
    [Column("Leader")] public string? Leader { get; set; }
    [Column("BirthOfPlace")] public string? BirthOfPlace { get; set; }
    [Column("DateOfBirth")] public DateTime? DateOfBirth { get; set; }
    [Column("OriginPlace")] public string? OriginPlace { get; set; }
    [Column("IsMarried")] public string? IsMarried { get; set; }
    [Column("HouseType")] public string? HouseType { get; set; }
    [Column("HouseHold")] public string? HouseHold { get; set; }
    [Column("NationCode")] public string? NationCode { get; set; }
    [Column("FaithCode")] public string? FaithCode { get; set; }
    [Column("PostCode")] public string? PostCode { get; set; }
    [Column("PostLevel")] public string? PostLevel { get; set; }
    [Column("DuteCode")] public string? DuteCode { get; set; }
    [Column("SoSeNo")] public string? SoSeNo { get; set; }
    [Column("Health")] public string? Health { get; set; }
    [Column("Recruit")] public string? Recruit { get; set; }
    [Column("BankCode")] public string? BankCode { get; set; }
    [Column("BankAccount")] public string? BankAccount { get; set; }
    [Column("Specialty")] public string? Specialty { get; set; }
    [Column("State")] public string? State { get; set; }
    [Column("WorkDate")] public DateTime? WorkDate { get; set; }
    [Column("InDate")] public DateTime? InDate { get; set; }
    [Column("OutDate")] public DateTime? OutDate { get; set; }
    [Column("RetireDate")] public DateTime? RetireDate { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("IDCard")] public string? IDCard { get; set; }
    [Column("JobsKind")] public string? JobsKind { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
}
