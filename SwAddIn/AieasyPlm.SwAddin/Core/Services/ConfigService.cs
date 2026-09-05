using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace AieasyPlm.SwAddin.Core.Services;

/// <summary>配置服务：读取 appsettings.json 和 property-map.json</summary>
public class ConfigService
{
    private readonly LogService _log;
    private readonly string _configDir;

    public AppSettings Settings { get; private set; } = new();
    public Dictionary<string, Dictionary<string, string>> PropertyMap { get; private set; } = new();

    public string ConfigDir => _configDir;

    public ConfigService(LogService log)
    {
        _log = log;
        // Use the DLL's actual directory, not AppDomain.BaseDirectory (which points to SW install dir)
        var dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppDomain.CurrentDomain.BaseDirectory;
        _configDir = Path.Combine(dllDir, "Config");
        Directory.CreateDirectory(_configDir);
    }

    public void Load()
    {
        // 加载 appsettings.json
        var settingsPath = Path.Combine(_configDir, "appsettings.json");
        if (File.Exists(settingsPath))
        {
            try
            {
                var json = File.ReadAllText(settingsPath);
                Settings = JsonConvert.DeserializeObject<AppSettings>(json) ?? new AppSettings();
                _log.Info($"加载配置: {settingsPath}");
            }
            catch (Exception ex)
            {
                _log.Warn($"配置加载失败，使用默认值: {ex.Message}");
                Settings = new AppSettings();
                SaveSettings(); // 写入默认配置
            }
        }
        else
        {
            _log.Info("配置文件不存在，创建默认配置");
            SaveSettings();
        }

        // 加载 property-map.json
        var mapPath = Path.Combine(_configDir, "property-map.json");
        if (File.Exists(mapPath))
        {
            try
            {
                var json = File.ReadAllText(mapPath);
                PropertyMap = JsonConvert.DeserializeObject<Dictionary<string, Dictionary<string, string>>>(json)
                    ?? GetDefaultPropertyMap();
            }
            catch (Exception ex)
            {
                _log.Warn($"属性映射加载失败，使用默认值: {ex.Message}");
                PropertyMap = GetDefaultPropertyMap();
            }
        }
        else
        {
            PropertyMap = GetDefaultPropertyMap();
            SavePropertyMap();
        }
    }

    public void SaveSettings()
    {
        var path = Path.Combine(_configDir, "appsettings.json");
        var json = JsonConvert.SerializeObject(Settings, Formatting.Indented);
        File.WriteAllText(path, json);
    }

    public void SavePropertyMap()
    {
        var path = Path.Combine(_configDir, "property-map.json");
        var json = JsonConvert.SerializeObject(PropertyMap, Formatting.Indented);
        File.WriteAllText(path, json);
    }

    private static Dictionary<string, Dictionary<string, string>> GetDefaultPropertyMap()
    {
        return new Dictionary<string, Dictionary<string, string>>
        {
            ["PDMAT"] = new()
            {
                ["C1"] = "SW-Material",
                ["C2"] = "SW-Mass",
                ["C3"] = "Description",
                ["C4"] = "Number",
                ["C5"] = "Author"
            },
            ["PDDFL"] = new()
            {
                ["C1"] = "SW-LastSavedBy",
                ["C2"] = "SW-FileSize"
            }
        };
    }
}

/// <summary>appsettings.json 配置模型</summary>
public class AppSettings
{
    [JsonProperty("PlmServer")]
    public PlmServerSettings PlmServer { get; set; } = new();

    [JsonProperty("Sync")]
    public SyncSettings Sync { get; set; } = new();

    [JsonProperty("Log")]
    public LogSettings Log { get; set; } = new();
}

public class PlmServerSettings
{
    [JsonProperty("BaseUrl")]
    public string BaseUrl { get; set; } = "http://127.0.0.1:5000";

    [JsonProperty("TimeoutSeconds")]
    public int TimeoutSeconds { get; set; } = 60;
}

public class SyncSettings
{
    [JsonProperty("AutoSync")]
    public bool AutoSync { get; set; } = true;

    [JsonProperty("RetryIntervalSeconds")]
    public int RetryIntervalSeconds { get; set; } = 300;

    [JsonProperty("MaxRetries")]
    public int MaxRetries { get; set; } = 5;
}

public class LogSettings
{
    [JsonProperty("Enabled")]
    public bool Enabled { get; set; } = true;

    [JsonProperty("Level")]
    public string Level { get; set; } = "Info";

    [JsonProperty("RetainDays")]
    public int RetainDays { get; set; } = 30;
}
