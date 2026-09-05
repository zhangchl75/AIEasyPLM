using AieasyPlm.SwAddin.Core.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AieasyPlm.SwAddin.Core.Services;

/// <summary>PLM API 服务：封装所有 HTTP 调用，统一错误处理和重试</summary>
public class PlmApiService
{
    private readonly ConfigService _config;
    private readonly AuthService _auth;
    private readonly LogService _log;
    private readonly HttpClient _client;

    private string BaseUrl => _config.Settings.PlmServer.BaseUrl.TrimEnd('/');
    private int TimeoutSeconds => _config.Settings.PlmServer.TimeoutSeconds;

    public PlmApiService(ConfigService config, AuthService auth, LogService log)
    {
        _config = config;
        _auth = auth;
        _log = log;

        _client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(config.Settings.PlmServer.TimeoutSeconds)
        };
    }

    #region PDM 操作（检入/检出/撤销检出）

    /// <summary>检入选中的 PDDFL/PDMAT 对象</summary>
    public async Task<bool> CheckInAsync(List<int> ddfLIDS, List<int> dmatPIDS)
    {
        var result = await PostAsync<JObject>("/api/PDMOperation/check-in",
            new { ddfLIDS, dmatPIDS, operationDesc = "" });
        return result != null;
    }

    /// <summary>检出选中的 PDDFL/PDMAT 对象</summary>
    public async Task<bool> CheckOutAsync(List<int> ddfLIDS, List<int> dmatPIDS)
    {
        var result = await PostAsync<JObject>("/api/PDMOperation/check-out",
            new { ddfLIDS, dmatPIDS, operationDesc = "" });
        return result != null;
    }

    /// <summary>撤销检出选中的 PDDFL/PDMAT 对象</summary>
    public async Task<bool> CancelCheckOutAsync(List<int> ddfLIDS, List<int> dmatPIDS)
    {
        var result = await PostAsync<JObject>("/api/PDMOperation/cancel-check-out",
            new { ddfLIDS, dmatPIDS, operationDesc = "" });
        return result != null;
    }

    #endregion

    #region PDDFL / PDMAT 按文件名查询

    /// <summary>按完整文件名查询 PDDFL 文档对象</summary>
    public async Task<PlmDocInfo?> GetDocInfoByFileNameAsync(string fileName)
    {
        try
        {
            var items = await GetPagedAsync<PlmDocInfo>("/api/PDDFL",
                new Dictionary<string, string> { { "keyword", fileName }, { "pageSize", "10" } });
            if (items == null || items.Count == 0) return null;

            // 精确匹配文件名
            return items.FirstOrDefault(x =>
                string.Equals(x.FileName, fileName, StringComparison.OrdinalIgnoreCase))
                ?? items.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _log.Error($"查询 PDDFL 失败 [{fileName}]: {ex.Message}");
            return null;
        }
    }

    /// <summary>查询 PDMAT 零部件（按 iCode）</summary>
    public async Task<PlmPartInfo?> GetPartInfoByCodeAsync(string iCode)
    {
        try
        {
            var items = await GetPagedAsync<PlmPartInfo>("/api/PDMAT",
                new Dictionary<string, string> { { "keyword", iCode }, { "pageSize", "10" } });
            if (items == null || items.Count == 0) return null;

            return items.FirstOrDefault(x =>
                string.Equals(x.ICode, iCode, StringComparison.OrdinalIgnoreCase))
                ?? items.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _log.Error($"查询 PDMAT 失败 [{iCode}]: {ex.Message}");
            return null;
        }
    }

    /// <summary>查询与 PDDFL 关联的 PDMAT（通过 PDPTD 表）</summary>
    public async Task<List<PlmPartInfo>?> GetPartsByDocIdAsync(int pdflId)
    {
        try
        {
            var ptdItems = await GetPagedAsync<PdptdLink>("/api/PDPTD",
                new Dictionary<string, string> { { "pddflId", pdflId.ToString() }, { "pageSize", "50" } });
            if (ptdItems == null || ptdItems.Count == 0) return null;

            var parts = new List<PlmPartInfo>();
            foreach (var link in ptdItems)
            {
                if (link.PdmatId <= 0) continue;
                var item = await GetPagedAsync<PlmPartInfo>("/api/PDMAT",
                    new Dictionary<string, string> { { "keyword", link.PdmatId.ToString() }, { "pageSize", "5" } });
                if (item != null && item.Count > 0)
                {
                    var part = item.FirstOrDefault(x => x.Id == link.PdmatId);
                    if (part != null) parts.Add(part);
                }
            }
            return parts;
        }
        catch (Exception ex)
        {
            _log.Error($"查询关联零部件失败 [pdflId={pdflId}]: {ex.Message}");
            return null;
        }
    }

    /// <summary>新增文档（FormData 上传文件 + 创建 PDDFL + PDDVE + PDDIROBJ）
    /// 自动处理 SW 文件锁：先尝试直接读，失败则复制到临时目录后上传</summary>
    public async Task<CreateDocResult> CreateDocWithFileAsync(string filePath, int pddirId, string? dirCode = null, string? creator = null, Dictionary<string,string>? extraProperties = null)
    {
        var result = new CreateDocResult();
        string? tempCopyPath = null;
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) { result.Error = "未登录"; return result; }

            var fileName = Path.GetFileName(filePath);
            var fileNo = Path.GetFileNameWithoutExtension(filePath);
            var ext = Path.GetExtension(filePath).ToLower();

            // 尝试打开文件（SW 可能持有写锁，尝试用读共享打开）
            Stream fileStream;
            try
            {
                fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            }
            catch (IOException)
            {
                // SW 独占锁 → 复制到临时目录
                _log.Info($"文件被锁定，复制到临时目录: {fileName}");
                tempCopyPath = Path.Combine(Path.GetTempPath(), "AIEasyPLM", "Upload", fileName);
                Directory.CreateDirectory(Path.GetDirectoryName(tempCopyPath)!);
                File.Copy(filePath, tempCopyPath, true);
                fileStream = new FileStream(tempCopyPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            }

            using (fileStream)
            using (var form = new MultipartFormDataContent())
            {
                form.Add(new StringContent(fileName), "FileName");
                form.Add(new StringContent(fileNo), "FileNo");
                form.Add(new StringContent("ISCAD"), "FileClassCode");
                form.Add(new StringContent(pddirId.ToString()), "PDDIRId");
                if (!string.IsNullOrEmpty(dirCode))
                    form.Add(new StringContent(dirCode), "DirCode");
                if (!string.IsNullOrEmpty(creator))
                {
                    form.Add(new StringContent(creator), "Creator");
                    form.Add(new StringContent(creator), "Owner");
                }

                // 附加属性（PDCNT 映射的 SW 属性 → PDDFL 字段）
                if (extraProperties != null && extraProperties.Count > 0)
                {
                    var json = JsonConvert.SerializeObject(extraProperties);
                    form.Add(new StringContent(json, Encoding.UTF8, "application/json"), "ExtraProperties");
                }

                var fileContent = new StreamContent(fileStream);
                var contentType = ext switch
                {
                    ".pdf" => "application/pdf",
                    _ => "application/octet-stream"
                };
                fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
                form.Add(fileContent, "file", fileName);

                var url = $"{BaseUrl}/api/PDDFL/with-file";
                var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var response = await _client.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _log.Error($"创建文档失败: HTTP {(int)response.StatusCode} - {body}");
                    result.Error = $"服务器返回 {(int)response.StatusCode}";
                    try
                    {
                        var errWrapper = JsonConvert.DeserializeObject<JObject>(body);
                        var msg = errWrapper?["message"]?.Value<string>();
                        if (!string.IsNullOrEmpty(msg)) result.Error = msg;
                    }
                    catch { }
                    return result;
                }

                var wrapper = JsonConvert.DeserializeObject<JObject>(body);
                var code = wrapper?["code"]?.Value<int>() ?? -1;
                if (code == 200)
                {
                    result.Success = true;
                    _log.Info($"文档创建成功: {fileName} → PDDIR={pddirId}");
                    return result;
                }
                else
                {
                    result.Error = wrapper?["message"]?.Value<string>() ?? $"业务错误 code={code}";
                    return result;
                }
            }
        }
        catch (Exception ex)
        {
            _log.Error($"创建文档异常 [{filePath}]: {ex}");
            result.Error = ex.Message;
            return result;
        }
        finally
        {
            // 清理临时副本
            if (tempCopyPath != null)
            {
                try { File.Delete(tempCopyPath); } catch { }
            }
        }
    }

    /// <summary>分页查询辅助方法</summary>
    private async Task<List<T>?> GetPagedAsync<T>(string path, Dictionary<string, string>? extraParams = null)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            var queryParams = new List<string> { "pageSize=500" };
            if (extraParams != null)
                foreach (var kv in extraParams)
                    queryParams.Add($"{kv.Key}={Uri.EscapeDataString(kv.Value)}");

            var url = $"{BaseUrl}{path}?{string.Join("&", queryParams)}";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode) return null;

            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var data = wrapper?["data"];
            var itemsArr = data?["items"] as JArray;
            if (itemsArr == null) return null;

            return itemsArr.ToObject<List<T>>();
        }
        catch (Exception ex)
        {
            _log.Error($"分页查询异常 [{path}]: {ex.Message}");
            return null;
        }
    }

    #endregion

    #region 鉴权

    /// <summary>检查服务器是否可达</summary>
    public async Task<bool> PingAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var response = await _client.GetAsync($"{BaseUrl}/api/Auth/login", cts.Token);
            return true; // 能连接即返回（即使返回401）
        }
        catch
        {
            return false;
        }
    }

    #endregion

    #region 装配体提交

    /// <summary>获取 MinIO 预签名上传 URL</summary>
    public async Task<List<UploadUrlEntry>?> GetUploadUrlsAsync(List<string> fileNames)
    {
        return await PostAsync<List<UploadUrlEntry>>(
            "/api/SwAddin/get-upload-urls",
            new { fileNames });
    }

    /// <summary>上传文件到 MinIO（使用预签名 URL）</summary>
    public async Task<bool> UploadToMinioAsync(string uploadUrl, string filePath, string contentType)
    {
        try
        {
            using var fileStream = File.OpenRead(filePath);
            var content = new StreamContent(fileStream);
            content.Headers.ContentType = new MediaTypeHeaderValue(contentType);

            using var uploadClient = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            var response = await uploadClient.PutAsync(uploadUrl, content);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _log.Error($"MinIO 上传失败 [{filePath}]: {ex.Message}");
            return false;
        }
    }

    /// <summary>提交装配体数据到 PLM</summary>
    public async Task<SubmitResultDto?> SubmitAssemblyAsync(AssemblySubmitDto dto)
    {
        return await PostAsync<SubmitResultDto>("/api/SwAddin/submit-assembly", dto);
    }

    /// <summary>上传缩略图</summary>
    public async Task<bool> UploadThumbnailAsync(string objectClass, int objectId, string imagePath)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return false;

            using var form = new MultipartFormDataContent();
            using var fileStream = File.OpenRead(imagePath);
            var fileContent = new StreamContent(fileStream);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(fileContent, "file", Path.GetFileName(imagePath));

            var url = $"{BaseUrl}/api/SwAddin/upload-thumbnail?objectClass={objectClass}&objectId={objectId}";
            var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _log.Error($"缩略图上传失败: {ex.Message}");
            return false;
        }
    }

    /// <summary>检查重复</summary>
    public async Task<List<DuplicateCheckItem>?> CheckDuplicateAsync(string objectClass, List<string> names)
    {
        return await PostAsync<List<DuplicateCheckItem>>(
            "/api/SwAddin/check-duplicate",
            new { objectClass, names });
    }

    /// <summary>检查文件是否被修改（比对 PLM 最新版本的 FileSize）</summary>
    public async Task<List<CheckModifiedItem>?> CheckModifiedAsync(List<string> fileNames)
    {
        return await PostAsync<List<CheckModifiedItem>>(
            "/api/SwAddin/check-modified",
            new { fileNames });
    }

    #endregion

    #region AI 对话

    /// <summary>AI 对话</summary>
    public async Task<string?> ChatAsync(string message, string? conversationId = null,
        object? context = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["message"] = message,
            ["conversationId"] = conversationId
        };
        if (context != null) body["context"] = context;

        var result = await PostAsync<AiChatResponse>("/api/Ai/chat", body);
        return result?.Reply;
    }

    #endregion

    #region PDCNT 属性列

    /// <summary>获取指定文件类型的属性列定义（按 LINESNO 排序）。fileType 为 null 时加载全部</summary>
    public async Task<List<PdcntColumn>?> GetPdcntColumnsAsync(string? fileType)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null)
            {
                _log.Warn("GetPdcntColumnsAsync: 未登录，跳过");
                return null;
            }

            var url = string.IsNullOrEmpty(fileType)
                ? $"{BaseUrl}/api/PDCNT?pageSize=500"
                : $"{BaseUrl}/api/PDCNT?pageSize=500&keyword={Uri.EscapeDataString(fileType)}";
            _log.Info($"GetPdcntColumnsAsync: 请求 {url}");

            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            _log.Info($"GetPdcntColumnsAsync: HTTP {response.StatusCode}, body 长度={body.Length}");

            if (!response.IsSuccessStatusCode)
            {
                _log.Warn($"GetPdcntColumnsAsync: 请求失败, body={body.Substring(0, Math.Min(body.Length, 300))}");
                return null;
            }

            // API 返回 { code, data: { items, total, page, pageSize } }
            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var data = wrapper?["data"];
            var itemsArr = data?["items"] as JArray;
            if (itemsArr == null)
            {
                _log.Warn($"GetPdcntColumnsAsync: items 数组为空, data={data}");
                return null;
            }

            _log.Info($"GetPdcntColumnsAsync: 获取到 {itemsArr.Count} 条 PDCNT 记录");
            var columns = itemsArr.ToObject<List<PdcntColumn>>();
            // 按 LinesNo 排序（与 SQL ORDER BY LINESNO 一致）
            columns?.Sort((a, b) =>
            {
                if (int.TryParse(a.LinesNo, out var ai) && int.TryParse(b.LinesNo, out var bi))
                    return ai.CompareTo(bi);
                return string.Compare(a.LinesNo, b.LinesNo, StringComparison.OrdinalIgnoreCase);
            });

            return columns;
        }
        catch (Exception ex)
        {
            _log.Error($"获取 PDCNT 列定义失败: {ex.Message}");
            return null;
        }
    }

    #endregion

    #region DDTP 文件类型图标

    /// <summary>获取所有 DDTP 文件类型记录（含 Typpic 图标数据）</summary>
    public async Task<List<DdtpRecord>?> GetDdtpListAsync()
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null)
            {
                _log.Warn("GetDdtpListAsync: 未登录，跳过");
                return null;
            }

            var url = $"{BaseUrl}/api/DDTP?pageSize=500";
            _log.Info($"GetDdtpListAsync: 请求 {url}");

            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _log.Warn($"GetDdtpListAsync: 请求失败, HTTP {response.StatusCode}");
                return null;
            }

            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var data = wrapper?["data"];
            var itemsArr = data?["items"] as JArray;
            if (itemsArr == null)
            {
                _log.Warn("GetDdtpListAsync: items 数组为空");
                return null;
            }

            var records = itemsArr.ToObject<List<DdtpRecord>>();
            _log.Info($"GetDdtpListAsync: 获取到 {records?.Count ?? 0} 条 DDTP 记录");
            return records;
        }
        catch (Exception ex)
        {
            _log.Error($"获取 DDTP 列表失败: {ex.Message}");
            return null;
        }
    }

    #endregion

    #region ADICS 字典（属性卡片下拉框用）

    /// <summary>从 ADICS 表获取指定 dicClass 的字典条目（用于属性卡片下拉框）</summary>
    public async Task<List<AdicsItem>?> GetAdicsByClassAsync(string dicClass)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            var url = $"{BaseUrl}/api/ADICS?pageSize=500&dicClass={Uri.EscapeDataString(dicClass)}";
            _log.Info($"GetAdicsByClassAsync: {dicClass} → {url}");

            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _log.Warn($"GetAdicsByClassAsync: HTTP {response.StatusCode}");
                return null;
            }

            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var data = wrapper?["data"];
            var itemsArr = data?["items"] as JArray;
            if (itemsArr == null) return null;

            var items = itemsArr.ToObject<List<AdicsItem>>();
            _log.Info($"GetAdicsByClassAsync: {dicClass} → {items?.Count ?? 0} 条");
            return items;
        }
        catch (Exception ex)
        {
            _log.Error($"获取 ADICS 字典失败 [{dicClass}]: {ex.Message}");
            return null;
        }
    }

    /// <summary>按关键字搜索 ADICS 条目（keyword 匹配 DicClass/DicName/Remark），用于技术要求等模糊查询</summary>
    public async Task<List<AdicsItem>?> SearchAdicsByKeywordAsync(string keyword)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            var url = $"{BaseUrl}/api/ADICS?pageSize=500&keyword={Uri.EscapeDataString(keyword)}";
            _log.Info($"SearchAdicsByKeywordAsync: {keyword} → {url}");

            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _log.Warn($"SearchAdicsByKeywordAsync: HTTP {response.StatusCode}");
                return null;
            }

            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var data = wrapper?["data"];
            var itemsArr = data?["items"] as JArray;
            if (itemsArr == null) return null;

            var items = itemsArr.ToObject<List<AdicsItem>>();
            _log.Info($"SearchAdicsByKeywordAsync: {keyword} → {items?.Count ?? 0} 条");
            return items;
        }
        catch (Exception ex)
        {
            _log.Error($"搜索 ADICS 失败 [{keyword}]: {ex.Message}");
            return null;
        }
    }

    /// <summary>创建 ADICS 条目</summary>
    public async Task<AdicsItem?> CreateAdicsAsync(string dicName, string remark, string dicClass)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            var url = $"{BaseUrl}/api/ADICS";
            var body = new { dicName, remark, dicClass };
            var json = JsonConvert.SerializeObject(body);
            _log.Info($"CreateAdicsAsync: {dicName} → {url}");

            var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _client.SendAsync(request);
            var respBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _log.Warn($"CreateAdicsAsync: HTTP {response.StatusCode}, body={respBody}");
                return null;
            }

            var wrapper = JsonConvert.DeserializeObject<JObject>(respBody);
            return wrapper?["data"]?.ToObject<AdicsItem>();
        }
        catch (Exception ex)
        {
            _log.Error($"创建 ADICS 失败 [{dicName}]: {ex.Message}");
            return null;
        }
    }

    /// <summary>更新 ADICS 条目</summary>
    public async Task<bool> UpdateAdicsAsync(int id, string dicName, string remark, string dicClass)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return false;

            var url = $"{BaseUrl}/api/ADICS/{id}";
            var body = new { id, dicName, remark, dicClass };
            var json = JsonConvert.SerializeObject(body);
            _log.Info($"UpdateAdicsAsync: id={id}, {dicName}");

            var request = new HttpRequestMessage(HttpMethod.Put, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _client.SendAsync(request);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _log.Error($"更新 ADICS 失败 [id={id}]: {ex.Message}");
            return false;
        }
    }

    /// <summary>删除 ADICS 条目</summary>
    public async Task<bool> DeleteAdicsAsync(int id)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return false;

            var url = $"{BaseUrl}/api/ADICS/{id}";
            _log.Info($"DeleteAdicsAsync: id={id}");

            var request = new HttpRequestMessage(HttpMethod.Delete, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _log.Error($"删除 ADICS 失败 [id={id}]: {ex.Message}");
            return false;
        }
    }

    #endregion

    #region ADIC 字典

    /// <summary>获取指定字典分类下的所有条目</summary>
    public async Task<List<DicsItem>?> GetDicsByClassAsync(string dicClass)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            var url = $"{BaseUrl}/api/ADIC?pageSize=500&dicClass={Uri.EscapeDataString(dicClass)}";
            _log.Info($"GetDicsByClassAsync: {dicClass} → {url}");

            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode) return null;

            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var data = wrapper?["data"];
            var itemsArr = data?["items"] as JArray;
            if (itemsArr == null) return null;

            return itemsArr.ToObject<List<DicsItem>>();
        }
        catch (Exception ex)
        {
            _log.Error($"获取字典失败 [{dicClass}]: {ex.Message}");
            return null;
        }
    }

    #endregion

    #region PDDIR + 对象查询（从PLM复制属性用）

    /// <summary>获取所有 PDDIR 目录（平铺列表，用于分类树构建）</summary>
    public async Task<List<PddirTreeNode>?> GetAllPddirItemsAsync()
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            var url = $"{BaseUrl}/api/PDDIR?pageSize=9999";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode) return null;

            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var data = wrapper?["data"];
            var itemsArr = data?["items"] as JArray;
            if (itemsArr == null) return null;

            return itemsArr.ToObject<List<PddirTreeNode>>();
        }
        catch (Exception ex)
        {
            _log.Error($"获取 PDDIR 列表失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>获取文件夹类型名称映射（用于目录树分类标题）</summary>
    public async Task<Dictionary<string, string>?> GetFolderTypeNamesAsync()
    {
        try
        {
            var items = await GetDicsByClassAsync("文件夹类型");
            if (items == null) return null;
            var map = new Dictionary<string, string>();
            foreach (var item in items)
                if (!string.IsNullOrEmpty(item.DicCode))
                    map[item.DicCode] = item.DicName ?? item.DicCode;
            return map;
        }
        catch { return null; }
    }

    /// <summary>获取文档库所需全部数据（PDDIR 目录 + PDDFL 对象 + PDDIROBJ 关联）</summary>
    public async Task<DocLibData?> GetDocLibDataAsync()
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            // 并行加载三个数据源
            var dirsTask = GetAllPddirItemsAsync();
            var pdflTask = GetPagedAsync<PlmDocInfo>("/api/PDDFL",
                new Dictionary<string, string> { { "pageSize", "99999" } });
            var dirobjTask = GetPagedAsync<JObject>("/api/PDDIROBJ",
                new Dictionary<string, string> { { "pageSize", "99999" }, { "objectClass", "PDDFL" } });

            await Task.WhenAll(dirsTask, pdflTask, dirobjTask);

            var dirs = (await dirsTask) ?? new List<PddirTreeNode>();
            var allDocs = (await pdflTask) ?? new List<PlmDocInfo>();
            var dirobjs = (await dirobjTask) ?? new List<JObject>();

            // 筛选 SW 文件类型
            var swExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".sldasm", ".sldprt", ".slddrw" };
            var docs = allDocs.Where(d => swExts.Contains(Path.GetExtension(d.FileName ?? ""))).ToList();

            // 构建 docId → PlmDocInfo 映射
            var docById = new Dictionary<int, PlmDocInfo>();
            foreach (var d in docs) docById[d.Id] = d;

            // 从 PDDIROBJ 提取关联关系：pddirId → objectId 列表
            var dirObjMap = new Dictionary<int, List<int>>();
            foreach (var obj in dirobjs)
            {
                var pddirId = obj["pddirId"]?.Value<int>() ?? obj["PddirId"]?.Value<int>() ?? 0;
                var objectId = obj["objectId"]?.Value<int>() ?? obj["ObjectId"]?.Value<int>() ?? 0;
                var objectClass = obj["objectClass"]?.Value<string>() ?? obj["ObjectClass"]?.Value<string>() ?? "";
                if (pddirId <= 0 || objectId <= 0 || objectClass != "PDDFL") continue;
                if (!docById.ContainsKey(objectId)) continue;

                if (!dirObjMap.ContainsKey(pddirId))
                    dirObjMap[pddirId] = new List<int>();
                if (!dirObjMap[pddirId].Contains(objectId))
                    dirObjMap[pddirId].Add(objectId);
            }

            // 构建目录→对象列表（含完整 PDDFL 信息）
            var dirObjects = new Dictionary<int, List<PlmDocInfo>>();
            foreach (var kv in dirObjMap)
            {
                var list = new List<PlmDocInfo>();
                foreach (var objId in kv.Value)
                    if (docById.TryGetValue(objId, out var doc))
                        list.Add(doc);
                if (list.Count > 0) dirObjects[kv.Key] = list;
            }

            _log.Info($"GetDocLibDataAsync: {dirs.Count} 目录, {docs.Count} SW文档, {dirobjs.Count} PDDIROBJ, {dirObjects.Count} 目录有对象");
            return new DocLibData { Directories = dirs, DirObjects = dirObjects, AllDocs = docs };
        }
        catch (Exception ex)
        {
            _log.Error($"获取文档库数据失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>获取文件夹类型名称映射（用于目录树分类标题）</summary>

    /// <summary>获取所有 PDDIR 目录（构建树用）</summary>
    public async Task<List<PddirTreeNode>?> GetPddirTreeAsync()
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            var url = $"{BaseUrl}/api/PDDIR?pageSize=9999";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode) return null;

            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var data = wrapper?["data"];
            var itemsArr = data?["items"] as JArray;
            if (itemsArr == null) return null;

            var allDirs = itemsArr.ToObject<List<PddirTreeNode>>();
            if (allDirs == null || allDirs.Count == 0) return new List<PddirTreeNode>();

            // 构建树：将 children 为空的节点关联到父节点
            var dirMap = new Dictionary<int, PddirTreeNode>();
            foreach (var d in allDirs) dirMap[d.Id] = d;

            foreach (var d in allDirs)
            {
                if (d.PId.HasValue && d.PId != 0 && dirMap.TryGetValue(d.PId.Value, out var parent))
                    parent.Children.Add(d);
            }

            // 只返回根节点（pId == null 或 0）
            var roots = allDirs.Where(d => d.PId == null || d.PId == 0).ToList();
            _log.Info($"GetPddirTreeAsync: {allDirs.Count} 个目录, {roots.Count} 个根节点");
            return roots;
        }
        catch (Exception ex)
        {
            _log.Error($"获取 PDDIR 树失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>查询 PDDFL 对象列表（通过 PDDIROBJVIEW）</summary>
    public async Task<List<PdflListItem>?> GetPdflListAsync(string? keyword, int? pddirId, int page, int pageSize)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            var ps = new List<string> { $"page={page}", $"pageSize={pageSize}", "objectClass=PDDFL" };
            if (!string.IsNullOrEmpty(keyword)) ps.Add($"keyword={Uri.EscapeDataString(keyword)}");
            if (pddirId.HasValue) ps.Add($"pddirId={pddirId.Value}");

            var url = $"{BaseUrl}/api/PDDIROBJVIEW?{string.Join("&", ps)}";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode) return null;

            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var data = wrapper?["data"];
            var itemsArr = data?["items"] as JArray;
            if (itemsArr == null) return null;

            var items = itemsArr.ToObject<List<PdflListItem>>();
            _log.Info($"GetPdflListAsync: keyword={keyword}, pddirId={pddirId} → {items?.Count ?? 0} 条");
            return items;
        }
        catch (Exception ex)
        {
            _log.Error($"查询 PDDFL 列表失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>获取 PDDFL 对象的完整属性（用于 PDCNT 映射填充）</summary>
    public async Task<Dictionary<string, object>?> GetPdflDetailAsync(int objectId)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            var url = $"{BaseUrl}/api/PDDFL/{objectId}";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode) return null;

            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var data = wrapper?["data"];
            if (data == null) return null;

            return data.ToObject<Dictionary<string, object>>();
        }
        catch (Exception ex)
        {
            _log.Error($"获取 PDDFL 详情失败 [{objectId}]: {ex.Message}");
            return null;
        }
    }

    /// <summary>获取文件下载预签名 URL（从 PLM MinIO）</summary>
    public async Task<string?> GetFileDownloadUrlAsync(int pdflId)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            var url = $"{BaseUrl}/api/SwAddin/get-download-url?objectId={pdflId}";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode) return null;

            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var downloadUrl = wrapper?["data"]?.Value<string>("downloadUrl");
            return downloadUrl;
        }
        catch (Exception ex)
        {
            _log.Error($"获取下载 URL 失败 [{pdflId}]: {ex.Message}");
            return null;
        }
    }

    /// <summary>从 URL 下载文件到指定本地路径</summary>
    public async Task<string?> DownloadToFileAsync(string downloadUrl, string saveDir, string fileName)
    {
        try
        {
            Directory.CreateDirectory(saveDir);
            var savePath = Path.Combine(saveDir, fileName);

            using var downloadClient = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            var response = await downloadClient.GetAsync(downloadUrl);
            if (!response.IsSuccessStatusCode) return null;

            using var fs = new FileStream(savePath, FileMode.Create, FileAccess.Write);
            await response.Content.CopyToAsync(fs);
            _log.Info($"文件下载完成: {savePath} ({new FileInfo(savePath).Length} bytes)");
            return savePath;
        }
        catch (Exception ex)
        {
            _log.Error($"下载文件失败 [{fileName}]: {ex.Message}");
            return null;
        }
    }

    /// <summary>下载 PDDFL 对象文件到本地目录（从后端 PDDVE.FileContent 获取）</summary>
    public async Task<string?> DownloadPdflFileAsync(int pdflId, string? saveDir = null)
    {
        try
        {
            // Step 1: 获取 PDDFL 详情（含文件名，用于保存）
            var detail = await GetPdflDetailAsync(pdflId);
            var fileName = "";
            if (detail != null && detail.TryGetValue("fileName", out var fn) && fn != null)
                fileName = fn.ToString();
            if (string.IsNullOrEmpty(fileName))
                fileName = $"document_{pdflId}";

            // Step 2: 直接从后端下载文件内容
            var token = await _auth.GetValidTokenAsync();
            if (token == null)
            {
                _log.Warn("DownloadPdflFileAsync: 未登录");
                return null;
            }

            var url = $"{BaseUrl}/api/SwAddin/download-file/{pdflId}";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                var errBody = await response.Content.ReadAsStringAsync();
                _log.Warn($"DownloadPdflFileAsync: HTTP {(int)response.StatusCode}, body={errBody}");
                return null;
            }

            // Step 3: 保存到本地
            saveDir ??= Path.Combine(Path.GetTempPath(), "AIEasyPLM", "Downloads");
            Directory.CreateDirectory(saveDir);

            // 已存在同名文件 → 直接使用，不重复下载
            var savePath = Path.Combine(saveDir, fileName);
            if (File.Exists(savePath))
            {
                _log.Info($"文件已存在，跳过下载: {savePath}");
                return savePath;
            }

            using var fs = new FileStream(savePath, FileMode.Create, FileAccess.Write);
            await response.Content.CopyToAsync(fs);
            _log.Info($"文件下载完成: {savePath} ({new FileInfo(savePath).Length} bytes)");
            return savePath;
        }
        catch (Exception ex)
        {
            _log.Error($"DownloadPdflFileAsync 失败 [{pdflId}]: {ex.Message}");
            return null;
        }
    }

    #endregion

    #region 工作区（PDMWORK）

    /// <summary>获取当前用户的工作区列表</summary>
    public async Task<List<WorkspaceInfo>?> GetWorkspacesAsync()
    {
        try
        {
            var result = await GetPagedAsync<WorkspaceInfo>("/api/PDMWORK",
                new Dictionary<string, string> { { "pageSize", "999" } });
            return result;
        }
        catch (Exception ex)
        {
            _log.Error($"获取工作区列表失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>获取工作区磁盘目录下的文件列表</summary>
    public async Task<List<WorkspaceFileItem>?> GetWorkspaceFilesAsync(int workspaceId)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;

            var url = $"{BaseUrl}/api/PDMWORK/{workspaceId}/files";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode) return null;

            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            var itemsArr = wrapper?["data"]?["items"] as JArray;
            if (itemsArr == null) return new List<WorkspaceFileItem>();

            return itemsArr.ToObject<List<WorkspaceFileItem>>();
        }
        catch (Exception ex)
        {
            _log.Error($"获取工作区文件失败 [{workspaceId}]: {ex.Message}");
            return null;
        }
    }

    /// <summary>获取 ASYS 系统配置值（如 AllowImportFileAttr）</summary>
    public async Task<string?> GetAsysValueAsync(string key)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return null;
            var url = $"{BaseUrl}/api/ASYS/value?key={Uri.EscapeDataString(key)}";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode) return null;
            var wrapper = JsonConvert.DeserializeObject<JObject>(body);
            return wrapper?["data"]?["fvalue"]?.Value<string>();
        }
        catch (Exception ex)
        {
            _log.Error($"获取 ASYS 配置失败 [{key}]: {ex.Message}");
            return null;
        }
    }

    /// <summary>导入 BOM 树到 PDBOM 表</summary>
    public async Task<bool> ImportBomTreeAsync(BomImportRequestDto dto)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return false;
            var url = $"{BaseUrl}/api/PDBOM/import-tree";
            var body = JsonConvert.SerializeObject(dto);
            var request = new HttpRequestMessage(HttpMethod.Post, url)
            { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await _client.SendAsync(request);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _log.Error($"导入 BOM 树失败: {ex.Message}");
            return false;
        }
    }

    #endregion

    #region HTTP 辅助方法

    private async Task<T?> GetAsync<T>(string path)
    {
        try
        {
            var token = await _auth.GetValidTokenAsync();
            if (token == null) return default;

            var url = $"{BaseUrl}{path}";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode) return default;

            var apiResponse = JsonConvert.DeserializeObject<ApiResponseWrapper<T>>(body);
            return apiResponse != null && apiResponse.Code == 200 ? apiResponse.Data : default;
        }
        catch (Exception ex)
        {
            _log.Error($"API GET 异常 [{path}]: {ex.Message}");
            return default;
        }
    }

    private async Task<T?> PostAsync<T>(string path, object body)
    {
        var retries = 3;
        for (var i = 0; i < retries; i++)
        {
            try
            {
                var token = await _auth.GetValidTokenAsync();
                if (token == null)
                {
                    _log.Warn("未登录，无法调用 API");
                    return default;
                }

                var json = JsonConvert.SerializeObject(body);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var url = $"{BaseUrl}{path}";

                var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var response = await _client.SendAsync(request);
                var responseBody = await response.Content.ReadAsStringAsync();

                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    // Token 可能过期，尝试刷新后重试
                    if (await _auth.RefreshTokenAsync())
                    {
                        _log.Info("Token 已刷新，重试请求");
                        continue;
                    }
                    _log.Warn("Token 无效，需要重新登录");
                    return default;
                }

                if (!response.IsSuccessStatusCode)
                {
                    _log.Error($"API 错误 [{path}]: HTTP {response.StatusCode} — {responseBody}");
                    return default;
                }

                var apiResponse = JsonConvert.DeserializeObject<ApiResponseWrapper<T>>(responseBody);
                if (apiResponse == null || apiResponse.Code != 200)
                {
                    _log.Error($"API 业务错误 [{path}]: {apiResponse?.Message ?? "未知"}");
                    return default;
                }

                return apiResponse.Data;
            }
            catch (TaskCanceledException)
            {
                _log.Warn($"API 超时 [{path}] (尝试 {i + 1}/{retries})");
                if (i == retries - 1) return default;
                await Task.Delay(1000 * (i + 1)); // 指数退避
            }
            catch (Exception ex)
            {
                _log.Error($"API 异常 [{path}]: {ex.Message}");
                if (i == retries - 1) return default;
                await Task.Delay(1000 * (i + 1));
            }
        }
        return default;
    }

    #endregion
}

// 内部辅助类
internal class ApiResponseWrapper<T>
{
    public int Code { get; set; }
    public string? Message { get; set; }
    public T? Data { get; set; }
}

public class DuplicateCheckItem
{
    public string? Name { get; set; }
    public bool Exists { get; set; }
    public int? ExistingId { get; set; }
    public string? ExistingVersion { get; set; }
    /// <summary>检出状态: false=检入(绿色✓), true=检出(红色✗)</summary>
    public bool? CheckoutStatus { get; set; }
}

/// <summary>文件修改检查结果</summary>
public class CheckModifiedItem
{
    public string? FileName { get; set; }
    /// <summary>PLM 最新版本文件大小（字节），null=PLM中不存在</summary>
    public long? PlmFileSize { get; set; }
    public DateTime? PlmLastWriteTime { get; set; }
}

/// <summary>ADIC 字典条目</summary>
public class DicsItem
{
    public string? DicCode { get; set; }
    public string? DicName { get; set; }
    public string? DicClass { get; set; }
}

/// <summary>ADICS 简化字典条目（用于属性卡片下拉框）</summary>
public class AdicsItem
{
    public int Id { get; set; }
    public string? DicName { get; set; }
    public string? DicClass { get; set; }
    public string? Remark { get; set; }
}

/// <summary>DDTP 文件类型记录</summary>
public class DdtpRecord
{
    public string? FileTypeCode { get; set; }
    public string? FileTypeCodeName { get; set; }
    public string? Suffix { get; set; }
    /// <summary>图标 base64 或字节数组字符串</summary>
    public string? TypPic { get; set; }
}

public class AiChatResponse
{
    public string? Reply { get; set; }
    public string? ConversationId { get; set; }
}
