using Newtonsoft.Json;
using System;

namespace AieasyPlm.SwAddin.Core.Models;

/// <summary>离线队列条目</summary>
public class OfflineQueueItem
{
    /// <summary>唯一 ID</summary>
    [JsonProperty("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>操作类型</summary>
    [JsonProperty("type")]
    public string Type { get; set; } = "submit-assembly";

    /// <summary>序列化的请求数据</summary>
    [JsonProperty("data")]
    public AssemblySubmitDto? Data { get; set; }

    /// <summary>入队时间（UTC）</summary>
    [JsonProperty("queuedAt")]
    public DateTime QueuedAt { get; set; } = DateTime.UtcNow;

    /// <summary>已重试次数</summary>
    [JsonProperty("retryCount")]
    public int RetryCount { get; set; }

    /// <summary>最大重试次数</summary>
    [JsonProperty("maxRetries")]
    public int MaxRetries { get; set; } = 5;

    /// <summary>最后错误信息</summary>
    [JsonProperty("lastError")]
    public string? LastError { get; set; }

    /// <summary>是否超过最大重试次数</summary>
    [JsonIgnore]
    public bool IsExhausted => RetryCount >= MaxRetries;

    /// <summary>下次重试时间</summary>
    [JsonProperty("nextRetryAt")]
    public DateTime? NextRetryAt { get; set; }
}
