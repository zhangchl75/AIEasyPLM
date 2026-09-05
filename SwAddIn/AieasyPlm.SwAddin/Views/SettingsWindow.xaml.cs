using System.Windows;
using AieasyPlm.SwAddin.Core.Services;

namespace AieasyPlm.SwAddin.Views;

public partial class SettingsWindow : Window
{
    private readonly ConfigService _config;
    private readonly LogService _log;

    public SettingsWindow(ConfigService config, LogService log)
    {
        InitializeComponent();
        _config = config;
        _log = log;
        LoadSettings();
    }

    private void LoadSettings()
    {
        ServerUrl.Text = _config.Settings.PlmServer.BaseUrl;
        TimeoutSec.Text = _config.Settings.PlmServer.TimeoutSeconds.ToString();
        AutoSync.IsChecked = _config.Settings.Sync.AutoSync;
        SyncInterval.Text = _config.Settings.Sync.RetryIntervalSeconds.ToString();
        MaxRetries.Text = _config.Settings.Sync.MaxRetries.ToString();
        LogEnabled.IsChecked = _config.Settings.Log.Enabled;
        LogRetainDays.Text = _config.Settings.Log.RetainDays.ToString();
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        _config.Settings.PlmServer.BaseUrl = ServerUrl.Text.Trim();
        if (int.TryParse(TimeoutSec.Text, out var t)) _config.Settings.PlmServer.TimeoutSeconds = t;
        _config.Settings.Sync.AutoSync = AutoSync.IsChecked == true;
        if (int.TryParse(SyncInterval.Text, out var si)) _config.Settings.Sync.RetryIntervalSeconds = si;
        if (int.TryParse(MaxRetries.Text, out var mr)) _config.Settings.Sync.MaxRetries = mr;
        _config.Settings.Log.Enabled = LogEnabled.IsChecked == true;
        if (int.TryParse(LogRetainDays.Text, out var rd)) _config.Settings.Log.RetainDays = rd;

        _config.SaveSettings();
        _log.Info("设置已保存");

        // 保存 AI 配置到后端 appsettings（通过 API 或本地存储）
        // 这里将 AI 参数存储到本地 property-map.json 同级目录
        var aiConfig = new
        {
            Endpoint = AiEndpoint.Text.Trim(),
            ApiKey = AiApiKey.Text.Trim(),
            Model = AiModel.Text.Trim(),
            SystemPrompt = AiPrompt.Text.Trim()
        };
        var aiConfigPath = System.IO.Path.Combine(_config.ConfigDir, "ai-config.json");
        System.IO.File.WriteAllText(aiConfigPath,
            Newtonsoft.Json.JsonConvert.SerializeObject(aiConfig, Newtonsoft.Json.Formatting.Indented));

        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
