using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace AieasyPlm.SwAddin.Core.Models;

/// <summary>装配体提交请求 DTO（与后端 SubmitAssemblyRequestDto 对应）</summary>
public class AssemblySubmitDto
{
    [JsonProperty("assemblyName")]
    public string AssemblyName { get; set; } = "";

    [JsonProperty("assemblyCode")]
    public string AssemblyCode { get; set; } = "";

    [JsonProperty("projectCode")]
    public string? ProjectCode { get; set; }

    [JsonProperty("pddirId")]
    public int? PDDIRId { get; set; }

    [JsonProperty("parts")]
    public List<PartSubmitItem> Parts { get; set; } = new();

    [JsonProperty("files")]
    public List<FileSubmitItem> Files { get; set; } = new();

    [JsonProperty("bomTree")]
    public List<BomSubmitItem> BomTree { get; set; } = new();

    [JsonProperty("properties")]
    public List<PropertyMappingItem> Properties { get; set; } = new();
}

public class PartSubmitItem
{
    [JsonProperty("name")] public string Name { get; set; } = "";
    [JsonProperty("code")] public string Code { get; set; } = "";
    [JsonProperty("type")] public string? Type { get; set; }
    [JsonProperty("version")] public string Version { get; set; } = "A1.0";
    [JsonProperty("parentCode")] public string? ParentCode { get; set; }
    [JsonProperty("quantity")] public double Quantity { get; set; } = 1;
    [JsonProperty("level")] public int Level { get; set; }
}

public class FileSubmitItem
{
    [JsonProperty("objectCode")] public string ObjectCode { get; set; } = "";
    [JsonProperty("fileName")] public string FileName { get; set; } = "";
    [JsonProperty("fileSize")] public long FileSize { get; set; }
    [JsonProperty("fileHash")] public string FileHash { get; set; } = "";
    [JsonProperty("minioObjectName")] public string MinioObjectName { get; set; } = "";
    [JsonProperty("minioBucket")] public string MinioBucket { get; set; } = "aieasyplm";
}

public class BomSubmitItem
{
    [JsonProperty("parentCode")] public string? ParentCode { get; set; }
    [JsonProperty("objectCode")] public string ObjectCode { get; set; } = "";
    [JsonProperty("objectClass")] public string ObjectClass { get; set; } = "PDMAT";
    [JsonProperty("quantity")] public double Quantity { get; set; } = 1;
    [JsonProperty("level")] public int Level { get; set; }
    [JsonProperty("relativePath")] public string? RelativePath { get; set; }
}

public class PropertyMappingItem
{
    [JsonProperty("objectCode")] public string ObjectCode { get; set; } = "";
    [JsonProperty("targetTable")] public string TargetTable { get; set; } = "PDMAT";
    [JsonProperty("field")] public string Field { get; set; } = "";
    [JsonProperty("value")] public string Value { get; set; } = "";
}

/// <summary>提交响应 DTO</summary>
public class SubmitResultDto
{
    [JsonProperty("success")] public bool Success { get; set; }
    [JsonProperty("message")] public string Message { get; set; } = "";
    [JsonProperty("partsCreated")] public int PartsCreated { get; set; }
    [JsonProperty("docsCreated")] public int DocsCreated { get; set; }
    [JsonProperty("bomNodesCreated")] public int BomNodesCreated { get; set; }
    [JsonProperty("linksCreated")] public int LinksCreated { get; set; }
    [JsonProperty("errors")] public List<string> Errors { get; set; } = new();
}

/// <summary>上传 URL 响应</summary>
public class UploadUrlEntry
{
    [JsonProperty("fileName")] public string FileName { get; set; } = "";
    [JsonProperty("uploadUrl")] public string UploadUrl { get; set; } = "";
    [JsonProperty("objectName")] public string ObjectName { get; set; } = "";
    [JsonProperty("bucket")] public string Bucket { get; set; } = "";
    [JsonProperty("expiresAt")] public DateTime ExpiresAt { get; set; }
}

/// <summary>PDCNT 属性列定义</summary>
public class PdcntColumn
{
    [JsonProperty("fileAttr")] public string FileAttr { get; set; } = "";
    [JsonProperty("fileAttrName")] public string FileAttrName { get; set; } = "";
    [JsonProperty("linesNo")] public string? LinesNo { get; set; }
    /// <summary>默认值/字典类名：非空时该字段显示为下拉框，从 ADIC 表按 dicclass 取选项</summary>
    [JsonProperty("defaultValue")] public string? DefaultValue { get; set; }
    /// <summary>PDDFL 表属性映射（文档类型）</summary>
    [JsonProperty("docAttr")] public string? DocAttr { get; set; }
    /// <summary>PDMAT 表属性映射（零部件类型）</summary>
    [JsonProperty("partAttr")] public string? PartAttr { get; set; }
    [JsonProperty("fileType")] public string? FileType { get; set; }
    [JsonProperty("isFlag")] public bool IsFlag { get; set; }
    [JsonProperty("exeName")] public string? EXEName { get; set; }
}

/// <summary>PDDFL 对象列表项（从 PDDIROBJVIEW 返回）</summary>
public class PdflListItem
{
    [JsonProperty("objectId")] public int ObjectId { get; set; }
    [JsonProperty("objectName")] public string ObjectName { get; set; } = "";
    [JsonProperty("objectCode")] public string ObjectCode { get; set; } = "";
    [JsonProperty("objectType")] public string? ObjectType { get; set; }
    [JsonProperty("objectVersion")] public string? ObjectVersion { get; set; }
    [JsonProperty("objectClass")] public string? ObjectClass { get; set; }
    [JsonProperty("state")] public string? State { get; set; }
    [JsonProperty("checkoutStatus")] public bool? CheckoutStatus { get; set; }
    [JsonProperty("dirCode")] public string? DirCode { get; set; }
    [JsonProperty("creator")] public string? Creator { get; set; }
    [JsonProperty("createDate")] public string? CreateDate { get; set; }
}

/// <summary>PDDIR 树节点</summary>
public class PddirTreeNode
{
    [JsonProperty("id")] public int Id { get; set; }
    [JsonProperty("dirName")] public string DirName { get; set; } = "";
    [JsonProperty("dirCode")] public string? DirCode { get; set; }
    [JsonProperty("pId")] public int? PId { get; set; }
    [JsonProperty("folderType")] public string? FolderType { get; set; }
    [JsonProperty("children")] public List<PddirTreeNode> Children { get; set; } = new();
}

/// <summary>PDDFL 文档简要信息（用于主页 PLM 状态显示）</summary>
public class PlmDocInfo
{
    [JsonProperty("id")] public int Id { get; set; }
    [JsonProperty("fileName")] public string FileName { get; set; } = "";
    [JsonProperty("fileNo")] public string FileNo { get; set; } = "";
    [JsonProperty("lastVersion")] public string? LastVersion { get; set; }
    [JsonProperty("checkoutStatus")] public bool? CheckoutStatus { get; set; }
    [JsonProperty("state")] public string? State { get; set; }
    [JsonProperty("creator")] public string? Creator { get; set; }
    [JsonProperty("createDate")] public string? CreateDate { get; set; }
}

/// <summary>PDMAT 零部件简要信息（用于主页 PLM 状态显示）</summary>
public class PlmPartInfo
{
    [JsonProperty("id")] public int Id { get; set; }
    [JsonProperty("iCode")] public string ICode { get; set; } = "";
    [JsonProperty("iName")] public string IName { get; set; } = "";
    [JsonProperty("lastVersion")] public string? LastVersion { get; set; }
    [JsonProperty("checkoutStatus")] public bool? CheckoutStatus { get; set; }
    [JsonProperty("state")] public string? State { get; set; }
    [JsonProperty("creator")] public string? Creator { get; set; }
    [JsonProperty("createDate")] public string? CreateDate { get; set; }
}

/// <summary>文档库数据（PDDIR + PDDFL 对象 + PDDIROBJ 关联）</summary>
public class DocLibData
{
    public List<PddirTreeNode> Directories { get; set; } = new();
    /// <summary>PDDIR.id → 该目录下的 PDDFL 对象列表</summary>
    public Dictionary<int, List<PlmDocInfo>> DirObjects { get; set; } = new();
    /// <summary>所有 SW 文档对象列表</summary>
    public List<PlmDocInfo> AllDocs { get; set; } = new();
}

/// <summary>创建文档结果</summary>
public class CreateDocResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
}

/// <summary>PDPTD 文档-零部件关联记录</summary>
public class PdptdLink
{
    [JsonProperty("id")] public int Id { get; set; }
    [JsonProperty("pddflId")] public int PddflId { get; set; }
    [JsonProperty("pdmatId")] public int PdmatId { get; set; }
}

/// <summary>BOM 导入节点</summary>
public class BomImportNodeDto
{
    [JsonProperty("objectClass")] public string ObjectClass { get; set; } = "";
    [JsonProperty("objectId")] public string ObjectId { get; set; } = "";
    [JsonProperty("objectVersion")] public string ObjectVersion { get; set; } = "";
    [JsonProperty("quantity")] public double Quantity { get; set; } = 1;
    [JsonProperty("children")] public List<BomImportNodeDto> Children { get; set; } = new();
}

/// <summary>BOM 批量导入请求</summary>
public class BomImportRequestDto
{
    [JsonProperty("objectClass")] public string ObjectClass { get; set; } = "";
    [JsonProperty("objectId")] public string ObjectId { get; set; } = "";
    [JsonProperty("objectVersion")] public string ObjectVersion { get; set; } = "";
    [JsonProperty("children")] public List<BomImportNodeDto> Children { get; set; } = new();
}
