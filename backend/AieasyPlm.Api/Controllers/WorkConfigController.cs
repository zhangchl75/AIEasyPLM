using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class WorkConfigController : ControllerBase
{
    private static readonly string ConfigPath = Path.Combine(
        AppContext.BaseDirectory, "work_config.json");

    // 读取工作区配置
    [AllowAnonymous][HttpGet]
    public IActionResult Get()
    {
        if (!System.IO.File.Exists(ConfigPath))
            return Ok(new { rootPath = "" });
        var json = System.IO.File.ReadAllText(ConfigPath);
        return Content(json, "application/json");
    }

    // 保存工作区根路径
    [HttpPost]
    public IActionResult Save([FromBody] WorkConfigDto dto)
    {
        var json = JsonSerializer.Serialize(new { rootPath = dto.RootPath ?? "" });
        System.IO.File.WriteAllText(ConfigPath, json);
        return Ok(new { success = true });
    }

    public class WorkConfigDto { public string RootPath { get; set; } = ""; }
}
