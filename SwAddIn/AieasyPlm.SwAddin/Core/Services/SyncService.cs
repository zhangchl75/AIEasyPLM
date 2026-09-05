using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Timers;
using AieasyPlm.SwAddin.Core.Models;
using Newtonsoft.Json;

namespace AieasyPlm.SwAddin.Core.Services;

/// <summary>离线同步服务：队列管理 + 自动重试</summary>
public class SyncService : IDisposable
{
    private readonly PlmApiService _api;
    private readonly LogService _log;
    private readonly ConfigService _config;
    private readonly string _queueFile;
    private readonly object _lock = new();
    private System.Timers.Timer _timer;

    private List<OfflineQueueItem> _queue = new();
    private bool _isProcessing;

    public List<OfflineQueueItem> Queue
    {
        get { lock (_lock) return _queue.ToList(); }
    }

    public int PendingCount
    {
        get { lock (_lock) return _queue.Count(q => !q.IsExhausted); }
    }

    public int FailedCount
    {
        get { lock (_lock) return _queue.Count(q => q.IsExhausted); }
    }

    public bool IsOnline { get; private set; }

    public event Action QueueChanged;
    public event Action<bool> OnlineStateChanged;

    public SyncService(PlmApiService api, LogService log, ConfigService config)
    {
        _api = api;
        _log = log;
        _config = config;

        _queueFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AIEasyPLM", "SwAddin", "offline-queue.json");

        LoadQueue();

        if (_config.Settings.Sync.AutoSync)
            Start();
    }

    public void Start()
    {
        if (_timer != null) return;

        var interval = _config.Settings.Sync.RetryIntervalSeconds * 1000;
        _timer = new System.Timers.Timer(interval);
        _timer.Elapsed += async (_, _) =>
        {
            try { await ProcessQueueAsync(); }
            catch (Exception ex) { _log.Error($"同步定时器异常: {ex.Message}"); }
        };
        _timer.AutoReset = true;
        _timer.Start();

        _log.Info($"同步服务已启动（间隔 {_config.Settings.Sync.RetryIntervalSeconds}s）");

        // 立即检查一次
        _ = Task.Run(async () =>
        {
            try
            {
                await CheckOnlineAsync();
                await ProcessQueueAsync();
            }
            catch (Exception ex) { _log.Error($"同步初始检查异常: {ex.Message}"); }
        });
    }

    public void Stop()
    {
        _timer?.Stop();
        _timer?.Dispose();
        _timer = null;
        _log.Info("同步服务已停止");
    }

    public void Enqueue(AssemblySubmitDto data)
    {
        var item = new OfflineQueueItem
        {
            Type = "submit-assembly",
            Data = data,
            MaxRetries = _config.Settings.Sync.MaxRetries
        };

        lock (_lock)
        {
            _queue.Add(item);
        }

        SaveQueue();
        _log.Info($"已加入离线队列: {data.AssemblyName} (队列长度: {PendingCount})");
        QueueChanged?.Invoke();

        if (IsOnline)
            Task.Run(ProcessQueueAsync);
    }

    public async Task SyncNowAsync()
    {
        _log.Info("手动触发同步");
        await CheckOnlineAsync();
        await ProcessQueueAsync();
    }

    public void ClearProcessed()
    {
        lock (_lock) { _queue.Clear(); }
        SaveQueue();
        QueueChanged?.Invoke();
    }

    public void RemoveFailed(string id)
    {
        lock (_lock) { _queue.RemoveAll(q => q.Id == id && q.IsExhausted); }
        SaveQueue();
        QueueChanged?.Invoke();
    }

    #region 内部实现

    private async Task CheckOnlineAsync()
    {
        var wasOnline = IsOnline;
        IsOnline = await _api.PingAsync();

        if (wasOnline != IsOnline)
        {
            _log.Info($"网络状态变化: {(IsOnline ? "在线" : "离线")}");
            OnlineStateChanged?.Invoke(IsOnline);
        }
    }

    private async Task ProcessQueueAsync()
    {
        if (_isProcessing) return;

        List<OfflineQueueItem> pending;
        lock (_lock)
        {
            pending = _queue.Where(q => !q.IsExhausted)
                .OrderBy(q => q.QueuedAt).ToList();
        }

        if (pending.Count == 0) return;

        if (!IsOnline)
        {
            await CheckOnlineAsync();
            if (!IsOnline) return;
        }

        _isProcessing = true;
        _log.Info($"开始处理离线队列 ({pending.Count} 条)");

        foreach (var item in pending)
        {
            try
            {
                if (item.Data == null) continue;

                var result = await _api.SubmitAssemblyAsync(item.Data);

                if (result != null)
                {
                    lock (_lock) { _queue.Remove(item); }
                    _log.Info($"离线提交成功: {item.Data.AssemblyName}");
                }
                else
                {
                    item.RetryCount++;
                    item.LastError = "提交失败（无响应）";
                    item.NextRetryAt = DateTime.UtcNow.AddMinutes(Math.Pow(2, item.RetryCount));
                    _log.Warn($"离线提交失败 [{item.Data.AssemblyName}] (重试 {item.RetryCount}/{item.MaxRetries})");
                }
            }
            catch (Exception ex)
            {
                item.RetryCount++;
                item.LastError = ex.Message;
                item.NextRetryAt = DateTime.UtcNow.AddMinutes(Math.Pow(2, item.RetryCount));
                _log.Error($"离线提交异常 [{item.Data?.AssemblyName}]: {ex.Message}");
            }

            SaveQueue();
            QueueChanged?.Invoke();
        }

        _isProcessing = false;
        _log.Info($"离线队列处理完毕 (剩余: {PendingCount})");
    }

    private void LoadQueue()
    {
        try
        {
            if (!File.Exists(_queueFile)) return;

            var json = File.ReadAllText(_queueFile);
            lock (_lock)
            {
                _queue = JsonConvert.DeserializeObject<List<OfflineQueueItem>>(json) ?? new List<OfflineQueueItem>();
            }
            _log.Info($"加载离线队列: {_queue.Count} 条");
        }
        catch (Exception ex)
        {
            _log.Warn($"加载离线队列失败: {ex.Message}");
            _queue = new List<OfflineQueueItem>();
        }
    }

    private void SaveQueue()
    {
        try
        {
            var dir = Path.GetDirectoryName(_queueFile);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            List<OfflineQueueItem> snapshot;
            lock (_lock) { snapshot = _queue.ToList(); }

            var json = JsonConvert.SerializeObject(snapshot, Formatting.Indented);
            File.WriteAllText(_queueFile, json);
        }
        catch (Exception ex)
        {
            _log.Warn($"保存离线队列失败: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _timer?.Stop();
        _timer?.Dispose();
    }

    #endregion
}
