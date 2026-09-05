using Newtonsoft.Json;
using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace AieasyPlm.SwAddin.Core.Services;

/// <summary>鉴权服务：登录、Token 管理（DPAPI 加密本地存储）</summary>
public class AuthService
{
    private readonly ConfigService _config;
    private readonly LogService _log;
    private readonly string _tokenFile;

    private string? _accessToken;
    private string? _refreshToken;
    private DateTime _tokenExpiry = DateTime.MinValue;

    public bool IsLoggedIn => !string.IsNullOrEmpty(_accessToken) && _tokenExpiry > DateTime.UtcNow;
    public string? CurrentAccount { get; private set; }
    public string? CurrentAccountName { get; private set; }
    public string? CurrentDisplayName => CurrentAccountName ?? CurrentAccount;
    public string? AccessToken => _accessToken;

    // 登录状态变化事件
    public event Action<bool>? LoginStateChanged;

    public AuthService(ConfigService config, LogService log)
    {
        _config = config;
        _log = log;
        _tokenFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AIEasyPLM", "SwAddin", "token.dat");

        // 启动时尝试加载已有 token
        LoadToken();
    }

    /// <summary>登录，返回 (LoginResult, 错误消息)。成功时 errorMessage 为 null</summary>
    public async Task<(Models.LoginResult? Result, string? ErrorMessage)> LoginAsync(string account, string password)
    {
        try
        {
            var baseUrl = _config.Settings.PlmServer.BaseUrl.TrimEnd('/');
            var loginUrl = $"{baseUrl}/api/Auth/login";
            var json = JsonConvert.SerializeObject(new { account, password });
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            _log.Info($"正在登录: {loginUrl}, 账号: {account}");

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            var response = await client.PostAsync(loginUrl, content);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                var msg = $"HTTP {(int)response.StatusCode}: {(body.Length > 200 ? body.Substring(0, 200) : body)}";
                _log.Warn($"登录失败: {msg}");
                return (null, msg);
            }

            var result = JsonConvert.DeserializeObject<PlmApiResponse<Models.LoginResult>>(body);
            if (result?.Data == null || result.Code != 200)
            {
                var msg = result?.Message ?? (body.Length > 200 ? body.Substring(0, 200) : body);
                _log.Warn($"登录失败: {msg}");
                return (null, msg);
            }

            _accessToken = result.Data.Token;
            _refreshToken = result.Data.RefreshToken;
            _tokenExpiry = DateTime.UtcNow.AddHours(2);
            CurrentAccount = result.Data.Account;
            CurrentAccountName = result.Data.AccountName;

            SaveToken();
            _log.Info($"登录成功: {CurrentAccount} ({CurrentDisplayName})");
            LoginStateChanged?.Invoke(true);

            return (result.Data, null);
        }
        catch (Exception ex)
        {
            var msg = $"网络异常: {ex.Message}";
            _log.Error($"登录异常: {ex}");
            return (null, msg);
        }
    }

    /// <summary>刷新 Token</summary>
    public async Task<bool> RefreshTokenAsync()
    {
        if (string.IsNullOrEmpty(_refreshToken))
            return false;

        try
        {
            var baseUrl = _config.Settings.PlmServer.BaseUrl.TrimEnd('/');
            var json = JsonConvert.SerializeObject(new { refreshToken = _refreshToken });
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            var response = await client.PostAsync($"{baseUrl}/api/Auth/refresh-token", content);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode) return false;

            var result = JsonConvert.DeserializeObject<PlmApiResponse<Models.LoginResult>>(body);
            if (result?.Data == null || result.Code != 200) return false;

            _accessToken = result.Data.Token;
            _refreshToken = result.Data.RefreshToken;
            _tokenExpiry = DateTime.UtcNow.AddHours(2);
            CurrentAccount = result.Data.Account;

            SaveToken();
            _log.Info("Token 已刷新");
            return true;
        }
        catch (Exception ex)
        {
            _log.Warn($"Token 刷新失败: {ex.Message}");
            return false;
        }
    }

    /// <summary>退出登录</summary>
    public void Logout()
    {
        _accessToken = null;
        _refreshToken = null;
        _tokenExpiry = DateTime.MinValue;
        CurrentAccount = null;
        CurrentAccountName = null;

        try { File.Delete(_tokenFile); } catch { }
        _log.Info("已退出登录");
        LoginStateChanged?.Invoke(false);
    }

    /// <summary>获取有效 Token（自动刷新）</summary>
    public async Task<string?> GetValidTokenAsync()
    {
        if (!string.IsNullOrEmpty(_accessToken) && _tokenExpiry > DateTime.UtcNow.AddMinutes(5))
            return _accessToken;

        if (await RefreshTokenAsync())
            return _accessToken;

        return null;
    }

    #region Token 持久化（DPAPI）

    private void SaveToken()
    {
        try
        {
            var data = JsonConvert.SerializeObject(new
            {
                token = _accessToken,
                refreshToken = _refreshToken,
                expiry = _tokenExpiry,
                account = CurrentAccount,
                accountName = CurrentAccountName
            });

            var plainBytes = Encoding.UTF8.GetBytes(data);
            var encrypted = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);

            var dir = Path.GetDirectoryName(_tokenFile)!;
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(_tokenFile, encrypted);
        }
        catch (Exception ex)
        {
            _log.Warn($"Token 保存失败: {ex.Message}");
        }
    }

    private void LoadToken()
    {
        try
        {
            if (!File.Exists(_tokenFile)) return;

            var encrypted = File.ReadAllBytes(_tokenFile);
            var plainBytes = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            var json = Encoding.UTF8.GetString(plainBytes);
            dynamic? data = JsonConvert.DeserializeObject(json);

            if (data == null) return;

            _accessToken = (string?)data.token;
            _refreshToken = (string?)data.refreshToken;
            _tokenExpiry = (DateTime?)data.expiry ?? DateTime.MinValue;
            CurrentAccount = (string?)data.account;
            CurrentAccountName = (string?)data.accountName;

            _log.Info($"已加载本地 Token: {CurrentAccount}");
        }
        catch (Exception ex)
        {
            _log.Info($"无有效本地 Token: {ex.Message}");
        }
    }

    #endregion
}

/// <summary>简易 API 响应包装（用于 Token 解析）</summary>
internal class PlmApiResponse<T>
{
    public int Code { get; set; }
    public string? Message { get; set; }
    public T? Data { get; set; }
}
