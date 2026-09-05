using System;
using System.Collections.Generic;

namespace AieasyPlm.SwAddin.Core.Models;

/// <summary>通用 API 响应包装</summary>
public class PlmApiResponse<T>
{
    public int Code { get; set; }
    public string Message { get; set; } = "success";
    public T? Data { get; set; }
    public long Timestamp { get; set; }

    public bool IsSuccess => Code == 200;
}

/// <summary>登录结果</summary>
public class LoginResult
{
    public string Token { get; set; } = "";
    public string? RefreshToken { get; set; }
    public string Account { get; set; } = "";
    public string? AccountName { get; set; }
    public string? UserGroup { get; set; }
}

/// <summary>BOM 节点模型</summary>
public class BomNode
{
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string? Type { get; set; }
    public string? Configuration { get; set; }
    public double Quantity { get; set; } = 1;
    public int Level { get; set; }
    public string? FilePath { get; set; }
    public List<BomNode> Children { get; set; } = new();
    public Dictionary<string, string> CustomProperties { get; set; } = new();
}

/// <summary>SW 文件信息</summary>
public class SwFileInfo
{
    public string FileName { get; set; } = "";
    public string FilePath { get; set; } = "";
    public long FileSize { get; set; }
    public string? FileHash { get; set; }
    public string? ObjectCode { get; set; }
}

/// <summary>工作区信息（PDMWORK）</summary>
public class WorkspaceInfo
{
    public int Id { get; set; }
    public string? WorkName { get; set; }
    public string? WorkDir { get; set; }
    public string? ObjectClass { get; set; }
    public string? DocumentClass { get; set; }
    public string? State { get; set; }
    public string? Creator { get; set; }
}

/// <summary>工作区文件项</summary>
public class WorkspaceFileItem
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "file"; // "file" | "dir"
    public long Size { get; set; }
    public string? LastWrite { get; set; }
}
