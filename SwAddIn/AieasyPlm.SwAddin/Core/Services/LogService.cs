using System;
using System.Diagnostics;
using System.IO;

namespace AieasyPlm.SwAddin.Core.Services;

/// <summary>简易日志服务（使用 Trace，按天滚动）</summary>
public class LogService : IDisposable
{
    private readonly string _logDir;
    private readonly string _logFile;
    private readonly object _lock = new();
    private bool _enabled = true;

    public LogService()
    {
        _logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AIEasyPLM", "SwAddin", "Logs");
        Directory.CreateDirectory(_logDir);

        _logFile = Path.Combine(_logDir, $"swaddin_{DateTime.Now:yyyyMMdd}.log");

        // 清理过期日志
        CleanOldLogs(30);
    }

    public void SetEnabled(bool enabled) => _enabled = enabled;

    public void Debug(string msg) => Write("DEBUG", msg);
    public void Info(string msg) => Write("INFO", msg);
    public void Warn(string msg) => Write("WARN", msg);
    public void Error(string msg) => Write("ERROR", msg);

    private void Write(string level, string message)
    {
        if (!_enabled) return;

        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";

        lock (_lock)
        {
            try
            {
                File.AppendAllText(_logFile, line + Environment.NewLine);
                Trace.WriteLine($"[AIEasyPLM] {line}");
            }
            catch
            {
                // 日志写入失败不应影响主流程
            }
        }
    }

    private void CleanOldLogs(int retainDays)
    {
        try
        {
            var cutoff = DateTime.Now.AddDays(-retainDays);
            foreach (var file in Directory.GetFiles(_logDir, "swaddin_*.log"))
            {
                if (File.GetCreationTime(file) < cutoff)
                {
                    try { File.Delete(file); } catch { }
                }
            }
        }
        catch { }
    }

    public void Dispose()
    {
        Trace.Flush();
    }
}
