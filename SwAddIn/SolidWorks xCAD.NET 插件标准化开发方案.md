# SolidWorks xCAD.NET 插件标准化开发方案

> 修订版本 v2.0 | 2026-07-12
>
> 基于 AIEasyPLM 后端实际架构，补充鉴权、API 调用链、属性映射、离线队列、AI 助手等完整设计

## 1. 方案概述

本文档为 **SolidWorks 插件 + AIEasyPLM 后端** 完整开发规范，基于 xCAD.NET 官方脚手架，覆盖从登录鉴权、装配体 BOM 提交、属性映射、离线队列到 AI 设计助手的全链路设计。

**架构总览：**

```
┌─ SolidWorks 客户端 ─────────────────────────────────────────────┐
│  AieasyPlm.SwAddin (.NET Framework 4.8 + xCAD.NET + WPF)        │
│  ┌─ WPF 任务窗格 ──┬── Core/Services ──┬── 本地存储 ──────────┐ │
│  │ 登录/状态/BOM   │ AuthService       │ token.dat (DPAPI)     │ │
│  │ 同步管理/设置   │ PlmApiService     │ offline-queue.json    │ │
│  │ AI 助手对话     │ SwDocumentService │ appsettings.json      │ │
│  │                 │ SyncService       │ property-map.json     │ │
│  │                 │ ConfigService     │                       │ │
│  └─────────────────┴──────────────────┴───────────────────────┘ │
└───────────────────────┬─────────────────────────────────────────┘
                        │ HTTP/HTTPS (JWT Bearer)
                        ▼
┌─ AIEasyPLM 后端 (.NET 8) ───────────────────────────────────────┐
│  ┌──────────────────┐  ┌──────────────────────────────────┐     │
│  │ 新增控制器        │  │ 已有控制器                        │     │
│  │ SwAddinController │  │ PDMAT / PDDFL / PDBOM / PDPTD    │     │
│  │ AiController      │  │ PDMATH / PDMWORK / Auth          │     │
│  └──────┬───────────┘  └────────────┬─────────────────────┘     │
│         │                           │                           │
│  ┌──────┴───────────────────────────┴──────────────────────┐    │
│  │  PostgreSQL (元数据/BOM树)  +  MinIO (SW文件/缩略图)      │    │
│  └─────────────────────────────────────────────────────────┘    │
└─────────────────────────────────────────────────────────────────┘
```

## 2. 固定技术栈

| 层 | 技术 | 说明 |
|---|------|------|
| 宿主框架 | .NET Framework 4.8 | 兼容 SW2018–2026，唯一选型 |
| 核心框架 | xCAD.NET >= 0.8.3 | 官方稳定版，禁止 alpha 预览 |
| IDE | VS2022 / VS2026 | 需管理员身份运行 |
| UI | WPF | SolidWorks 右侧任务窗格 |
| 网络 | HttpClient | 对接 AIEasyPLM HTTP API (JWT Bearer) |
| 配置 | JSON | appsettings.json / property-map.json |
| 日志 | System.Diagnostics.Trace | 按天滚动文本日志，支持分级 |
| 部署 | RegAsm + WiX MSI | 支持离线安装包 |

## 3. NuGet 依赖

```xml
<PackageReference Include="Xarial.XCad.SolidWorks" Version="0.8.3" />
<PackageReference Include="Xarial.XCad.Toolkit" Version="0.8.3" />
<PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
```

仅此三个第三方包，无额外依赖。版本可升级但禁止降级。

## 4. 项目创建

```bash
dotnet new install Xarial.XCad.Templates
dotnet new swaddin-csharp -n AieasyPlm.SwAddin -f net48 --add-wpf-taskpane --add-command-manager
```

若脚手架不可用，手动创建 `.csproj` + 标准目录结构（见第 5 节）。

## 5. 标准目录结构

```
AieasyPlm.SwAddin/
├── AieasyPlm.SwAddin.csproj          # .NET Framework 4.8
├── Properties/
│   └── AssemblyInfo.cs               # COM 注册 GUID、标题、描述
├── AddInEntry/
│   ├── PlmSwAddin.cs                 # 插件主入口：菜单注册、任务窗格、生命周期
│   └── CommandDefinitions.cs         # 按钮命令枚举（提交BOM、AI助手等）
├── Core/
│   ├── Models/
│   │   ├── PlmApiResponse.cs         # ApiResponse<T> / PagedResult<T>
│   │   ├── LoginResult.cs            # Token 响应 DTO
│   │   ├── AssemblySubmitDto.cs      # submit-assembly 请求/响应
│   │   ├── BomNode.cs                # BOM 节点模型
│   │   ├── SwFileInfo.cs             # SW 文件信息（路径、属性、大小）
│   │   ├── PropertyMapping.cs        # SW 属性 → PLM C1-C9 映射定义
│   │   └── OfflineQueueItem.cs       # 离线队列条目
│   ├── Services/
│   │   ├── AuthService.cs            # 登录、Token 管理（DPAPI 加密本地存储）
│   │   ├── PlmApiService.cs          # 所有 HTTP 调用封装（统一错误处理、重试）
│   │   ├── SwDocumentService.cs      # SW COM 操作：读属性、递归遍历 BOM、缩略图
│   │   ├── SyncService.cs            # 离线队列管理、定时自动重试
│   │   ├── ConfigService.cs          # 读取 appsettings.json / property-map.json
│   │   └── LogService.cs             # Trace 日志（按天滚动、分级）
│   └── Converters/
│       └── SwPropertyMapper.cs       # SW 自定义属性 → PLM DTO 字段（依据 property-map.json）
├── Views/
│   ├── PlmTaskPane.xaml              # 任务窗格主容器
│   ├── PlmTaskPane.xaml.cs
│   ├── LoginControl.xaml             # 登录面板
│   ├── LoginControl.xaml.cs
│   ├── AssemblyControl.xaml          # 主操作面板（装配体信息 + 提交按钮）
│   ├── AssemblyControl.xaml.cs
│   ├── BomTreeControl.xaml           # BOM 树展示
│   ├── BomTreeControl.xaml.cs
│   ├── SyncStatusControl.xaml        # 同步状态 / 离线队列管理
│   ├── SyncStatusControl.xaml.cs
│   ├── AiChatControl.xaml            # AI 设计助手对话界面
│   ├── AiChatControl.xaml.cs
│   └── SettingsControl.xaml          # 设置面板
├── Config/
│   ├── appsettings.json              # 服务器地址、MinIO、同步策略、日志
│   └── property-map.json             # SW 属性 → C1-C9 字段映射规则
├── Resources/
│   ├── icon-16.png
│   ├── icon-20.png
│   └── icon-32.png
├── Deployment/
│   ├── Register.ps1                  # RegAsm 注册
│   ├── Unregister.ps1                # RegAsm 注销
│   └── Setup.wixproj                 # WiX MSI 打包（可选）
└── Tests/
    └── AieasyPlm.SwAddin.Tests/
        ├── AieasyPlm.SwAddin.Tests.csproj
        ├── SwDocumentServiceTests.cs
        └── PlmApiServiceTests.cs
```

## 6. 核心功能规范

### 6.1 插件基础能力

- xCAD 自动管理 SW COM 对象生命周期，杜绝内存泄漏
- 顶部菜单栏 "AIEasyPLM" 功能组
- 右侧 WPF 任务窗格常驻，多页签切换
- 插件加载/卸载完整生命周期

### 6.2 登录鉴权流程

```
首次使用 → 任务窗格显示登录面板
  ├─ 输入：服务器地址 + 账号 + 密码
  ├─ POST /api/Auth/login → { token(2h), refreshToken(30d), account, accountName }
  ├─ token 通过 Windows DPAPI (DataProtectionScope.CurrentUser) 加密存入本地 token.dat
  └─ 后续请求自动附带 Authorization: Bearer {token}

Token 过期处理：
  ├─ 请求返回 401 → 自动调 POST /api/Auth/refresh-token
  ├─ refresh-token 也过期 → 显示登录面板
  └─ 用户可随时手动退出（清除本地 token）

离线模式：
  └─ 服务器不可达时，可跳过登录进入离线模式（仅限本地 SW 操作，无法提交 PLM）
```

### 6.3 SW 属性读取与映射

**property-map.json** 定义映射规则（用户可编辑）：

```json
{
  "PDMAT": {
    "C1": "SW-Material",
    "C2": "SW-Mass",
    "C3": "Description",
    "C4": "Number",
    "C5": "Author"
  },
  "PDDFL": {
    "C1": "SW-LastSavedBy",
    "C2": "SW-FileSize"
  }
}
```

`SwPropertyMapper` 读取 SW 自定义属性字典，按映射表生成 PLM 字段更新列表。

### 6.4 BOM 遍历与提交

完整调用链：

```
SwDocumentService 读取装配体
  ├─ 获取根节点：名称、路径、配置
  ├─ 递归遍历所有组件 → List<PartSubmitItem>
  │   └─ 每个组件：配置名称、数量、层级、自定义属性
  ├─ 提取文件列表 → List<FileSubmitItem>
  │   └─ .sldprt / .sldasm / .slddrw 文件名、大小、SHA256
  └─ 生成缩略图（PNG, 200x150）

[在线模式]
  PlmApiService.SubmitAssemblyAsync()
    ├─ 1. POST /api/SwAddin/get-upload-urls → 获取 MinIO 预签名 URL（每个文件一个）
    ├─ 2. PUT 每个文件到 MinIO（并行上传）
    ├─ 3. POST /api/SwAddin/submit-assembly（元数据+BOM树+MinIO引用）
    ├─ 4. POST /api/SwAddin/upload-thumbnail（缩略图 multipart）
    └─ 5. 显示结果：成功 / 部分失败详情

[离线模式]
  SyncService.Enqueue(assemblyData)
    └─ 序列化到 offline-queue.json
    └─ 任务窗格显示 "待同步 (N)"
```

### 6.5 离线队列与同步

```
offline-queue.json 结构：
[
  {
    "id": "guid",
    "type": "submit-assembly",
    "data": { ... AssemblySubmitDto ... },
    "queuedAt": "2026-07-12T10:30:00Z",
    "retryCount": 0,
    "maxRetries": 5,
    "lastError": null
  }
]

SyncService 行为：
  ├─ 定时器每 5 分钟检查网络可达性
  ├─ 网络恢复 → 按 FIFO 顺序依次提交
  │   ├─ 成功 → 从队列移除
  │   ├─ 失败 → retryCount++，指数退避重试（1min/2min/4min/8min/16min）
  │   └─ 超过 maxRetries → 标记 "需人工处理"
  └─ UI 事件通知：队列状态变化 → 更新 SyncStatusControl
```

### 6.6 AI 设计助手

```
任务窗格 "💬 AI助手" 页签

┌─────────────────────────────────┐
│  💬 AI 设计助手                  │
│  🟢 在线 | 上下文: 减速器总成     │
├─────────────────────────────────┤
│  👤 齿轮比应该设多少？           │
│  🤖 当前装配体共3级齿轮传动...   │
├─────────────────────────────────┤
│  [输入...]                [发送] │
│  📎 ☐ 附带BOM ☐ 附带属性        │
└─────────────────────────────────┘

POST /api/Ai/chat
  Request:  { message, conversationId?, context?: { assemblyName, bomSummary[], partProperties } }
  Response: { reply, conversationId, tokensUsed }

后端代理转发到 LLM API（OpenAI 兼容接口），Key 统一管理不暴露给客户端。
可注入 PLM 上下文（当前装配体的 BOM 摘要、零件属性等）提升回答质量。
```

## 7. 后端新增端点

### 7.1 Auth 补充

| 方法 | 路由 | 说明 |
|------|------|------|
| `POST` | `/api/Auth/refresh-token` | `{ refreshToken }` → `{ token, refreshToken, account }` |
| `POST` | `/api/Auth/login` | **修改**：返回值增加 `refreshToken` 字段 |

`refreshToken` 为长期 JWT（30天），含 `"tokenType": "refresh"` claim。`/refresh-token` 校验后颁发新的 2 小时 access token。

### 7.2 SwAddinController

| 方法 | 路由 | 说明 |
|------|------|------|
| `POST` | `/api/SwAddin/get-upload-urls` | 获取 MinIO 预签名上传 URL 列表 |
| `POST` | `/api/SwAddin/submit-assembly` | 聚合提交：创建零件+文档+BOM+关联（事务） |
| `POST` | `/api/SwAddin/upload-thumbnail` | 上传缩略图到 MinIO，更新 PDMVE.ThumbnailId |
| `GET` | `/api/SwAddin/check-duplicate` | 检查零件/文档是否已存在 |

### 7.3 AiController

| 方法 | 路由 | 说明 |
|------|------|------|
| `POST` | `/api/Ai/chat` | AI 对话（代理转发到 LLM） |

## 8. 配置文件

### appsettings.json（插件端）

```json
{
  "PlmServer": {
    "BaseUrl": "http://127.0.0.1:5000",
    "TimeoutSeconds": 60
  },
  "Sync": {
    "AutoSync": true,
    "RetryIntervalSeconds": 300,
    "MaxRetries": 5
  },
  "Log": {
    "Enabled": true,
    "Level": "Info",
    "RetainDays": 30
  }
}
```

### appsettings.json（后端补充）

```json
{
  "Minio": {
    "Endpoint": "127.0.0.1:9000",
    "AccessKey": "",
    "SecretKey": "",
    "Bucket": "aieasyplm",
    "UseSsl": false
  },
  "Ai": {
    "Provider": "OpenAI",
    "Endpoint": "https://api.openai.com/v1/chat/completions",
    "ApiKey": "",
    "Model": "gpt-4o",
    "MaxTokens": 4096,
    "SystemPrompt": "你是SolidWorks设计助手，帮助工程师解决CAD设计、材料选择、公差配合等问题。"
  }
}
```

## 9. 工程约束

- **目标框架**：.NET Framework 4.8，禁止 .NET Core/6/8
- **平台**：x64（适配 64 位 SolidWorks）
- **COM**：由 xCAD 全权管理，禁止手动 Interop / 手动 Release
- **端口**：插件 `HttpClient` 不受浏览器 CORS 限制，但仍建议后端 CORS 放开内网 IP
- **DTO 同步**：插件端 DTO 需与后端保持一致（手动同步，.NET Framework 与 .NET 8 无法共享项目）
- **文件大小**：单文件最大 500MB（MinIO 存储），后端 `[RequestSizeLimit]` 调整为 524288000
- **VS2026**：必须管理员身份运行，项目属性勾选「为 COM 互操作注册」，禁用代码裁剪

## 10. 部署

### 注册

```powershell
$dllPath = "$PSScriptRoot\AieasyPlm.SwAddin.dll"
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe" /codebase $dllPath
```

### 卸载

```powershell
$dllPath = "$PSScriptRoot\AieasyPlm.SwAddin.dll"
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe" /u $dllPath
```

### 代码签名（生产环境强烈建议）

使用 EV Code Signing Certificate 或自签名证书（开发环境）：
```powershell
signtool sign /f cert.pfx /p password /t http://timestamp.digicert.com AieasyPlm.SwAddin.dll
```

## 11. 版本兼容矩阵

| SolidWorks 版本 | xCAD 版本 | .NET Framework | 状态 |
|----------------|-----------|----------------|------|
| SW 2018-2021 | 0.8.3 | 4.8 | ✅ 支持 |
| SW 2022-2024 | 0.8.3+ | 4.8 | ✅ 支持 |
| SW 2025-2026 | >= 0.8.3 | 4.8 | ✅ 支持 |

## 12. 已知限制与后续规划

- V1：单次提交整个装配体，不支持增量更新 BOM
- V1：AI 助手每次请求无对话记忆（由 conversationId 实现多轮对话）
- V2：SW 内直接检出/检入 PLM 文档
- V2：属性双向同步（PLM → SW 自定义属性回写）
- V2：Windows 集成认证（SSO）
