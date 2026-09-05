namespace AieasyPlm.Service.Dtos;

// ==================== SwAddin 装配体提交 ====================

/// <summary>装配体提交通用响应</summary>
public class SubmitResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int PartsCreated { get; set; }
    public int DocsCreated { get; set; }
    public int BomNodesCreated { get; set; }
    public int LinksCreated { get; set; }
    public List<string> Errors { get; set; } = new();
}

/// <summary>装配体提交请求（聚合）</summary>
public class SubmitAssemblyRequestDto
{
    /// <summary>装配体根节点名称</summary>
    public string AssemblyName { get; set; } = "";

    /// <summary>装配体编号（ICode）</summary>
    public string AssemblyCode { get; set; } = "";

    /// <summary>所属项目编号（可选）</summary>
    public string? ProjectCode { get; set; }

    /// <summary>目标目录 ID（可选）</summary>
    public int? PDDIRId { get; set; }

    /// <summary>零件列表（含子装配体）</summary>
    public List<PartSubmitItemDto> Parts { get; set; } = new();

    /// <summary>文档（SW 文件）列表</summary>
    public List<FileSubmitItemDto> Files { get; set; } = new();

    /// <summary>BOM 树节点列表（扁平化，通过 ParentCode 关联）</summary>
    public List<BomSubmitItemDto> BomTree { get; set; } = new();

    /// <summary>属性映射（C1-C9）</summary>
    public List<PropertyMappingItemDto> Properties { get; set; } = new();
}

/// <summary>单个零件/子装配体</summary>
public class PartSubmitItemDto
{
    /// <summary>零件名称（IName）</summary>
    public string Name { get; set; } = "";

    /// <summary>零件编号（ICode），唯一标识，用于 BOM 关联</summary>
    public string Code { get; set; } = "";

    /// <summary>类型（如 PART / ASSEMBLY）</summary>
    public string? Type { get; set; }

    /// <summary>版本号（默认 A1.0）</summary>
    public string Version { get; set; } = "A1.0";

    /// <summary>所属父级 Code（用于层级关系）</summary>
    public string? ParentCode { get; set; }

    /// <summary>数量</summary>
    public double Quantity { get; set; } = 1;

    /// <summary>在装配体中的层级</summary>
    public int Level { get; set; }
}

/// <summary>文件信息（MinIO 引用）</summary>
public class FileSubmitItemDto
{
    /// <summary>关联的零件/装配体 Code</summary>
    public string ObjectCode { get; set; } = "";

    /// <summary>文件名（含扩展名）</summary>
    public string FileName { get; set; } = "";

    /// <summary>文件大小（字节）</summary>
    public long FileSize { get; set; }

    /// <summary>SHA256 哈希</summary>
    public string FileHash { get; set; } = "";

    /// <summary>MinIO 对象名（上传后的 key）</summary>
    public string MinioObjectName { get; set; } = "";

    /// <summary>MinIO Bucket</summary>
    public string MinioBucket { get; set; } = "aieasyplm";
}

/// <summary>BOM 树节点</summary>
public class BomSubmitItemDto
{
    /// <summary>父节点 Code（顶级节点为空或与 ObjectCode 相同）</summary>
    public string? ParentCode { get; set; }

    /// <summary>当前节点 Code</summary>
    public string ObjectCode { get; set; } = "";

    /// <summary>对象类型 PDMAT / PDDFL</summary>
    public string ObjectClass { get; set; } = "PDMAT";

    /// <summary>数量</summary>
    public double Quantity { get; set; } = 1;

    /// <summary>BOM 层级</summary>
    public int Level { get; set; }

    /// <summary>相对路径（SW 文件路径）</summary>
    public string? RelativePath { get; set; }
}

/// <summary>属性映射条目</summary>
public class PropertyMappingItemDto
{
    /// <summary>关联的零件/文档 Code</summary>
    public string ObjectCode { get; set; } = "";

    /// <summary>目标表：PDMAT / PDDFL</summary>
    public string TargetTable { get; set; } = "PDMAT";

    /// <summary>目标字段：C1 ~ C9</summary>
    public string Field { get; set; } = "";

    /// <summary>字段值</summary>
    public string Value { get; set; } = "";
}

// ==================== MinIO 上传 URL ====================

/// <summary>获取上传 URL 请求</summary>
public class GetUploadUrlsRequestDto
{
    public List<string> FileNames { get; set; } = new();
}

/// <summary>上传 URL 条目</summary>
public class UploadUrlItemDto
{
    public string FileName { get; set; } = "";
    public string UploadUrl { get; set; } = "";
    public string ObjectName { get; set; } = "";
    public string Bucket { get; set; } = "";
    /// <summary>预签名 URL 过期时间（UTC）</summary>
    public DateTime ExpiresAt { get; set; }
}

// ==================== 重复检查 ====================

/// <summary>重复检查请求</summary>
public class CheckDuplicateRequestDto
{
    /// <summary>对象类型：PDMAT / PDDFL</summary>
    public string ObjectClass { get; set; } = "PDMAT";
    /// <summary>要检查的名称列表</summary>
    public List<string> Names { get; set; } = new();
}

/// <summary>重复检查结果条目</summary>
public class DuplicateCheckItemDto
{
    public string Name { get; set; } = "";
    public bool Exists { get; set; }
    public int? ExistingId { get; set; }
    public string? ExistingVersion { get; set; }
    /// <summary>检出状态: false=检入, true=检出</summary>
    public bool? CheckoutStatus { get; set; }
}

/// <summary>文件修改检查请求</summary>
public class CheckModifiedRequestDto
{
    public List<string> FileNames { get; set; } = new();
}

/// <summary>文件修改检查结果条目</summary>
public class CheckModifiedItemDto
{
    public string FileName { get; set; } = "";
    /// <summary>PLM 最新版本的文件大小（字节），PDDVE 中不存在该文件则为 null</summary>
    public long? PlmFileSize { get; set; }
    /// <summary>PLM 最新版本的 LastWriteTime</summary>
    public DateTime? PlmLastWriteTime { get; set; }
}

// ==================== AI 对话 ====================

/// <summary>AI 聊天请求</summary>
public class AiChatRequestDto
{
    /// <summary>用户消息</summary>
    public string Message { get; set; } = "";

    /// <summary>会话 ID（多轮对话，可选）</summary>
    public string? ConversationId { get; set; }

    /// <summary>可选的 PLM 上下文</summary>
    public AiChatContextDto? Context { get; set; }
}

/// <summary>AI 聊天上下文（从 SW 插件注入）</summary>
public class AiChatContextDto
{
    /// <summary>当前装配体名称</summary>
    public string? AssemblyName { get; set; }

    /// <summary>BOM 摘要列表</summary>
    public List<AiBomSummaryDto>? BomSummary { get; set; }

    /// <summary>选中的零件属性</summary>
    public Dictionary<string, string>? PartProperties { get; set; }
}

/// <summary>BOM 摘要（精简版，用于 AI 上下文）</summary>
public class AiBomSummaryDto
{
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string? Type { get; set; }
    public double Quantity { get; set; }
}

/// <summary>AI 聊天响应</summary>
public class AiChatResponseDto
{
    public string Reply { get; set; } = "";
    public string? ConversationId { get; set; }
    public int TokensUsed { get; set; }
}
