namespace AieasyPlm.Service.Dtos;

/// <summary>
/// ACLN column display configuration for a table
/// </summary>
public class ColumnConfigDto
{
    public string ColumnName { get; set; } = null!;
    public string ChName { get; set; } = null!;
    public string? EnName { get; set; }
    public int DisplayIndex { get; set; }
    public bool IsVisable { get; set; }
    public bool IsReadonly { get; set; }
    public bool IsNotNull { get; set; }
    public int ColWidth { get; set; }
    public bool IsFix { get; set; }
    public bool? IsNeed { get; set; }
    public string? DefaultValue { get; set; }
    public bool? IsKey { get; set; }
    public bool RuleDisplay { get; set; }
    public int? RuleNo { get; set; }
}

public class TableConfigDto
{
    public string TableName { get; set; } = null!;
    public List<ColumnConfigDto> Columns { get; set; } = new();
}

public class AusrDto
{
    public string Account { get; set; } = null!;
    public string? AccountName { get; set; }
    public string? EmpNo { get; set; }
    public string? UserGroup { get; set; }
    public string? UserType { get; set; }
    public string? IsSSO { get; set; }
    public bool? IsOnline { get; set; }
    public DateTime CreateDate { get; set; }
    public string Creator { get; set; } = null!;
    public string? State { get; set; }
    public string? PCname { get; set; }
    public string? CardNo { get; set; }
    public string? LeastPwd { get; set; }
    public string? LongestPwd { get; set; }
    public string? ExpiredDate { get; set; }
    public string? FirstPwd { get; set; }
    public string? SignPicBase64 { get; set; }
}

public class CreateUpdateAusrDto
{
    public string Account { get; set; } = null!;
    public string? AccountName { get; set; }
    public string? EmpNo { get; set; }
    public string? Pwd { get; set; }
    public string? UserGroup { get; set; }
    public string? UserType { get; set; }
    public string? IsSSO { get; set; }
    public bool? IsOnline { get; set; }
    public string? State { get; set; }
    public string? PCname { get; set; }
    public string? CardNo { get; set; }
    public string? LeastPwd { get; set; }
    public string? LongestPwd { get; set; }
    public string? ExpiredDate { get; set; }
    public string? FirstPwd { get; set; }
    public string? SignPicBase64 { get; set; }
}

public class LoginDto
{
    public string Account { get; set; } = null!;
    public string Password { get; set; } = null!;
}

public class LoginResultDto
{
    public string Token { get; set; } = null!;
    public string? RefreshToken { get; set; }
    public string Account { get; set; } = null!;
    public string? AccountName { get; set; }
    public string? UserGroup { get; set; }
}

public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class ReorderDto
{
    public string Id { get; set; } = null!;
    public string Direction { get; set; } = null!; // "up" or "down"
}

public class ApiResponse<T>
{
    public int Code { get; set; }
    public string Message { get; set; } = "success";
    public T? Data { get; set; }
    public long Timestamp { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public static ApiResponse<T> Ok(T data) => new() { Code = 200, Data = data };
    public static ApiResponse<T> Fail(string msg, int code = 400) => new() { Code = code, Message = msg };
}

/// <summary>前端计算好的字段更新项</summary>
public class FieldUpdateDto
{
    public string Column { get; set; } = "";
    public string Value { get; set; } = "";
}

/// <summary>更新属性请求（前端已结合 PDCNT 映射 + Structure 数据计算出字段更新列表）</summary>
public class UpdatePropertiesDto
{
    public string ObjectClass { get; set; } = "";
    public int ObjectId { get; set; }
    public List<FieldUpdateDto> Updates { get; set; } = new();
}

/// <summary>导入结构文件请求</summary>
public class ImportStructureDto
{
    public string Content { get; set; } = "";
}

public class AsysDto
{
    public int Id { get; set; }
    public int? LinesNo { get; set; }
    public int? SortNo { get; set; }
    public string? CateCode { get; set; }
    public string? GroupName { get; set; }
    public string? FKey { get; set; }
    public string? FKeyName { get; set; }
    public string? FValue { get; set; }
    public bool? IsRead { get; set; }
    public bool? IsCheck { get; set; }
    public string? FDesc { get; set; }
    public bool? IsVisible { get; set; }
}

/// <summary>BOM 结构导入节点（递归）</summary>
public class BomImportNodeDto
{
    public string ObjectClass { get; set; } = "";       // PDDFL / PDMAT
    public string ObjectId { get; set; } = "";           // 对象 ID
    public string ObjectVersion { get; set; } = "";      // 版本
    public string ObjectName { get; set; } = "";         // 对象名称（用于匹配）
    public double Quantity { get; set; } = 1;
    public string? RelativePath { get; set; }
    public List<BomImportNodeDto> Children { get; set; } = new();
}

/// <summary>BOM 批量导入请求</summary>
public class BomImportRequestDto
{
    public string ObjectClass { get; set; } = "";        // 根节点类型
    public string ObjectId { get; set; } = "";           // 根节点 ID
    public string ObjectVersion { get; set; } = "";       // 根节点版本
    public List<BomImportNodeDto> Children { get; set; } = new();
}
