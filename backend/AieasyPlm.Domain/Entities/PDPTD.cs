using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("PDPTD")]
public class PDPTD
{
    [Key][Column("Id")] public int Id { get; set; }
    [Column("PDMVEId")] public int? PDMVEId { get; set; }
    [Column("PDDVEId")] public int? PDDVEId { get; set; }
    [Column("PDMATId")] public int? PDMATId { get; set; }
    [Column("PDMATVersion")] public string? PDMATVersion { get; set; }
    [Column("PDDFLId")] public int? PDDFLId { get; set; }
    [Column("PDDFLVersion")] public string? PDDFLVersion { get; set; }
    [Column("PartDocType")] public string? PartDocType { get; set; }
    [Column("CreateDate")] public DateTime? CreateDate { get; set; }
    [Column("Creator")] public string? Creator { get; set; }
    [Column("DocName")] public string? DocName { get; set; }
    [Column("IsShowDetail")] public bool? IsShowDetail { get; set; }
    [Column("Remark")] public string? Remark { get; set; }
}
