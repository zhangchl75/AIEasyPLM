using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AieasyPlm.Domain.Entities;

[Table("ACLN")]
public class ACLN
{
    [Key]
    [Column("ID")]
    public string ID { get; set; } = null!;

    [Column("tablename")]
    public string? tablename { get; set; }

    [Column("columnname")]
    public string? columnname { get; set; }

    [Column("chname")]
    public string? chname { get; set; }

    [Column("enname")]
    public string? enname { get; set; }

    [Column("displayindex")]
    public int? displayindex { get; set; }

    [Column("isvisable")]
    public bool isvisable { get; set; }

    [Column("isfix")]
    public bool isfix { get; set; }

    [Column("isreadonly")]
    public bool isreadonly { get; set; }

    [Column("colwidth")]
    public int colwidth { get; set; }

    [Column("RuleNo")] public int? RuleNo { get; set; }
    [Column("RuleDisplay")] public bool RuleDisplay { get; set; }
    [Column("RuleValueTable")] public string? RuleValueTable { get; set; }
    [Column("RuleValueField")] public string? RuleValueField { get; set; }
    [Column("ResultNo")] public int? ResultNo { get; set; }
    [Column("ResultDisplay")] public bool ResultDisplay { get; set; }
    [Column("IsPrice")] public bool IsPrice { get; set; }
    [Column("remark")] public string? remark { get; set; }
    [Column("IsNeed")] public bool? IsNeed { get; set; }
    [Column("IsNotNull")] public bool? IsNotNull { get; set; }
    [Column("IsBathChange")] public bool? IsBathChange { get; set; }
    [Column("uDef1")] public bool? uDef1 { get; set; }
    [Column("uDef2")] public string? uDef2 { get; set; }
    [Column("IsHead")] public bool? IsHead { get; set; }
    [Column("SchTCode")] public string? SchTCode { get; set; }
    [Column("SchAuObject")] public string? SchAuObject { get; set; }
    [Column("SchPermissionField")] public string? SchPermissionField { get; set; }
    [Column("IsSum")] public bool? IsSum { get; set; }
    [Column("FilterFieldShow")] public bool? FilterFieldShow { get; set; }
    [Column("QueryFieldShow")] public bool? QueryFieldShow { get; set; }
    [Column("DataWindowFieldShow")] public bool? DataWindowFieldShow { get; set; }
    [Column("IsChange")] public bool? IsChange { get; set; }
    [Column("RuleValueCondition")] public string? RuleValueCondition { get; set; }
    [Column("DefaultValue")] public string? DefaultValue { get; set; }
    [Column("IsKey")] public bool? IsKey { get; set; }
    [Column("DefaultSort")] public string? DefaultSort { get; set; }
    [Column("SortNo")] public int? SortNo { get; set; }
    [Column("KeyDownOpenFormMnuCode")] public string? KeyDownOpenFormMnuCode { get; set; }
    [Column("FormatString")] public string? FormatString { get; set; }
    [Column("CustFormText")] public string? CustFormText { get; set; }
    [Column("TopName")] public string? TopName { get; set; }
    [Column("TopCaption")] public string? TopCaption { get; set; }
    [Column("AutoBestFitColumns")] public bool? AutoBestFitColumns { get; set; }
    [Column("CustFieldButtonEvent")] public string? CustFieldButtonEvent { get; set; }
    [Column("ColumnAnnotate")] public string? ColumnAnnotate { get; set; }
    [Column("ShowFieldStyleForView")] public string? ShowFieldStyleForView { get; set; }
    [Column("ShowRowBackColorForView")] public bool? ShowRowBackColorForView { get; set; }
    [Column("ShowCellBackColorForView")] public bool? ShowCellBackColorForView { get; set; }
    [Column("ShowLightForView")] public bool? ShowLightForView { get; set; }
    [Column("OrderRefCheckCmd")] public string? OrderRefCheckCmd { get; set; }
}
