using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("AUSR")]
public class AUSR
{
    [Key]
    [Column("Account")]
    public string Account { get; set; } = null!;

    [Column("AccountName")]
    public string? AccountName { get; set; }

    [Column("EmpNo")]
    public string? EmpNo { get; set; }

    [Column("Pwd")]
    public string? Pwd { get; set; }

    [Column("UserGroup")]
    public string? UserGroup { get; set; }

    [Column("UserType")]
    public string? UserType { get; set; }

    [Column("LeastPwd")]
    public string? LeastPwd { get; set; }

    [Column("LongestPwd")]
    public string? LongestPwd { get; set; }

    [Column("ExpiredDate")]
    public string? ExpiredDate { get; set; }

    [Column("FirstPwd")]
    public string? FirstPwd { get; set; }

    [Column("IsSSO")]
    public string? IsSSO { get; set; }

    [Column("IsOnline")]
    public bool? IsOnline { get; set; }

    [Column("CreateDate")]
    public DateTime CreateDate { get; set; }

    [Column("Creator")]
    public string Creator { get; set; } = null!;

    [Column("State")]
    public string? State { get; set; }

    [Column("PCname")]
    public string? PCname { get; set; }

    [Column("SignPic")]
    public byte[]? SignPic { get; set; }

    [Column("CADSignPic")]
    public byte[]? CADSignPic { get; set; }

    [Column("CardNo")]
    public string? CardNo { get; set; }
}
