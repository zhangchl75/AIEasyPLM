using System.Text;
using System.Text.Json;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AieasyPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AiController : ControllerBase
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public AiController(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    /// <summary>AI 对话（代理转发到 LLM）</summary>
    [HttpPost("chat")]
    public async Task<ApiResponse<AiChatResponseDto>> Chat([FromBody] AiChatRequestDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Message))
            return ApiResponse<AiChatResponseDto>.Fail("消息不能为空", 400);

        var endpoint = _configuration["Ai:Endpoint"];
        var apiKey = _configuration["Ai:ApiKey"];
        var model = _configuration["Ai:Model"] ?? "gpt-4o";
        var maxTokens = int.TryParse(_configuration["Ai:MaxTokens"], out var mt) ? mt : 4096;
        var systemPrompt = _configuration["Ai:SystemPrompt"]
            ?? "你是 SolidWorks 设计助手，帮助工程师解决 CAD 设计、材料选择、公差配合等问题。";

        if (string.IsNullOrEmpty(endpoint))
            return ApiResponse<AiChatResponseDto>.Fail("AI 服务未配置（Ai:Endpoint）", 500);

        try
        {
            // 构建消息列表
            var messages = new List<object>();

            // System prompt（可注入 PLM 上下文）
            var systemContent = systemPrompt;
            if (dto.Context != null)
            {
                var ctxParts = new List<string>();
                if (!string.IsNullOrEmpty(dto.Context.AssemblyName))
                    ctxParts.Add($"当前装配体: {dto.Context.AssemblyName}");

                if (dto.Context.BomSummary is { Count: > 0 })
                {
                    var bomItems = dto.Context.BomSummary
                        .Take(50) // 限制上下文长度
                        .Select(b => $"  - {b.Code} {b.Name} x{b.Quantity}");
                    ctxParts.Add($"BOM 摘要:\n{string.Join("\n", bomItems)}");
                }

                if (dto.Context.PartProperties is { Count: > 0 })
                {
                    var props = dto.Context.PartProperties
                        .Select(kv => $"  {kv.Key}: {kv.Value}");
                    ctxParts.Add($"零件属性:\n{string.Join("\n", props)}");
                }

                if (ctxParts.Count > 0)
                    systemContent += "\n\n[PLM 上下文]\n" + string.Join("\n\n", ctxParts);
            }

            messages.Add(new { role = "system", content = systemContent });
            messages.Add(new { role = "user", content = dto.Message });

            // 构建请求体（OpenAI 兼容格式）
            var requestBody = new
            {
                model,
                messages,
                max_tokens = maxTokens,
                temperature = 0.7
            };

            var json = JsonSerializer.Serialize(requestBody);
            var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

            // 设置请求头
            var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = httpContent
            };

            if (!string.IsNullOrEmpty(apiKey))
            {
                request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {apiKey}");
            }

            var response = await _httpClient.SendAsync(request);
            var responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                return ApiResponse<AiChatResponseDto>.Fail(
                    $"AI 服务返回错误 ({response.StatusCode}): {responseBody[..Math.Min(responseBody.Length, 500)]}",
                    (int)response.StatusCode);
            }

            // 解析 OpenAI 兼容响应
            using var doc = JsonDocument.Parse(responseBody);
            var choices = doc.RootElement.GetProperty("choices");
            var firstChoice = choices[0];
            var reply = firstChoice.GetProperty("message").GetProperty("content").GetString() ?? "";

            var usage = doc.RootElement.TryGetProperty("usage", out var u)
                ? u.TryGetProperty("total_tokens", out var t) ? t.GetInt32() : 0
                : 0;

            return ApiResponse<AiChatResponseDto>.Ok(new AiChatResponseDto
            {
                Reply = reply,
                ConversationId = dto.ConversationId ?? Guid.NewGuid().ToString("N"),
                TokensUsed = usage
            });
        }
        catch (TaskCanceledException)
        {
            return ApiResponse<AiChatResponseDto>.Fail("AI 服务请求超时", 504);
        }
        catch (Exception ex)
        {
            return ApiResponse<AiChatResponseDto>.Fail($"AI 服务错误: {ex.Message}", 500);
        }
    }
}
