namespace AieasyPlm.Domain.Interfaces;

/// <summary>MinIO 对象存储服务接口</summary>
public interface IMinioService
{
    /// <summary>生成预签名上传 URL（有效期 15 分钟）</summary>
    Task<string> GetPresignedUploadUrlAsync(string objectName, int expirySeconds = 900);

    /// <summary>批量生成预签名上传 URL</summary>
    Task<List<UploadUrlEntry>> GetPresignedUploadUrlsAsync(List<string> objectNames, int expirySeconds = 900);

    /// <summary>上传文件到 MinIO</summary>
    Task UploadAsync(string objectName, Stream data, string contentType, long size);

    /// <summary>下载文件</summary>
    Task<(Stream Data, string ContentType, long Size)> DownloadAsync(string objectName);

    /// <summary>生成预签名下载 URL</summary>
    Task<string> GetPresignedDownloadUrlAsync(string objectName, int expirySeconds = 3600);

    /// <summary>删除文件</summary>
    Task DeleteAsync(string objectName);

    /// <summary>检查文件是否存在</summary>
    Task<bool> ExistsAsync(string objectName);

    /// <summary>确保 Bucket 存在</summary>
    Task EnsureBucketExistsAsync();
}

public class UploadUrlEntry
{
    public string FileName { get; set; } = "";
    public string UploadUrl { get; set; } = "";
    public string ObjectName { get; set; } = "";
    public string Bucket { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
}
