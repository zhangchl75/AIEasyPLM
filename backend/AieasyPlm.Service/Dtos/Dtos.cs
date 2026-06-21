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
