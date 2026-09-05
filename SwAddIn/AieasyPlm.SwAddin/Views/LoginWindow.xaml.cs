using System;
using System.Windows;
using System.Windows.Media;
using AieasyPlm.SwAddin.Core.Services;

namespace AieasyPlm.SwAddin.Views;

public partial class LoginWindow : Window
{
    private readonly AuthService _auth;
    private readonly ConfigService _config;
    private readonly LogService _log;

    public LoginWindow(AuthService auth, ConfigService config, LogService log)
    {
        InitializeComponent();
        _auth = auth;
        _config = config;
        _log = log;

        // 预填服务器地址
        ServerUrl.Text = _config.Settings.PlmServer.BaseUrl;

        // 回车自动登录
        KeyDown += (s, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter)
                OnLoginClick(this, null!);
        };
    }

    private async void OnLoginClick(object sender, RoutedEventArgs e)
    {
        var account = Account.Text.Trim();
        var password = Password.Password;

        if (string.IsNullOrEmpty(account) || string.IsNullOrEmpty(password))
        {
            ShowStatus("请输入账号和密码", true);
            return;
        }

        // 更新服务器地址到配置
        var baseUrl = ServerUrl.Text.Trim();
        if (string.IsNullOrEmpty(baseUrl))
        {
            ShowStatus("请输入服务器地址", true);
            return;
        }
        _config.Settings.PlmServer.BaseUrl = baseUrl;
        _config.SaveSettings();

        ShowStatus("登录中...", false);

        try
        {
            var (result, error) = await _auth.LoginAsync(account, password);
            if (result != null)
            {
                _log.Info($"登录成功: {result.Account}");
                DialogResult = true;
                Close();
            }
            else
            {
                ShowStatus(error ?? "登录失败，请检查账号密码和服务器地址", true);
            }
        }
        catch (Exception ex)
        {
            _log.Error($"登录异常: {ex.Message}");
            ShowStatus($"网络错误: {ex.Message}", true);
        }
    }

    private void ShowStatus(string msg, bool isError)
    {
        StatusText.Foreground = isError
            ? new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26))
            : new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55));
        StatusText.Text = msg;
    }
}
