# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Development Commands

```bash
# Build (Debug/Release)
dotnet build AieasyPlm.SwAddin.slnx -c Debug
dotnet build AieasyPlm.SwAddin.slnx -c Release

# Register for COM and launch SOLIDWORKS (Run as Administrator in PowerShell)
.\Deployment\DebugSetup.ps1                    # Debug build + register + prompt launch
.\Deployment\DebugSetup.ps1 -Configuration Release -Launch  # Release + auto-launch SW
.\Deployment\DebugSetup.ps1 -SkipBuild         # Skip build, only clean + register

# Register / Unregister manually (Run as Administrator)
.\Deployment\Register.ps1                      # Register Release DLL
.\Deployment\Register.ps1 -Configuration Debug # Register Debug DLL
.\Deployment\Register.ps1 -Unregister          # Unregister + clean SW command cache

# Clean cache
.\Deployment\CleanSwCache.ps1                  # Remove SW registry cache tabs
.\Deployment\FixEncoding.ps1                   # Fix source file encoding
.\Deployment\CheckReg.ps1                      # Check current COM registration status

# Must always run as Administrator for RegAsm COM registration
```

**Debugging in VS:** Set `AieasyPlm.SwAddin.csproj` → Debug → Start external program: `C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\SLDWORKS.exe`. Must run VS as Administrator.

---

## 1. Tech Stack

| Layer | Technology |
|-------|------------|
| Target Framework | .NET Framework 4.8 (x64 only) |
| SW API Wrapper | xCAD.NET 0.8.3 (Xarial.XCad.SolidWorks + Xarial.XCad.Toolkit) |
| UI | WPF (UserControl for task pane, Window for dialogs) |
| HTTP Client | System.Net.Http.HttpClient |
| JSON | Newtonsoft.Json 13.0.3 |
| Token Storage | Windows DPAPI (ProtectedData, CurrentUser scope) |
| Logging | System.Diagnostics.Trace + file (daily rolling) |
| COM Registration | RegAsm.exe (4.0.30319, x64) |
| Legacy COM | SWInteropPDM (VB6 interop DLL for property export) |

**Hard constraint:** .NET Framework 4.8 only — SolidWorks add-ins cannot use .NET Core/5+.

---

## 2. Project Structure

```
AieasyPlm.SwAddin/
├── AddInEntry/
│   └── PlmSwAddin.cs              # Plugin entry point: lifecycle, menu/ribbon registration, command routing
├── Core/
│   ├── Models/
│   │   ├── PlmApiResponse.cs      # ApiResponse<T>, LoginResult, BomNode, SwFileInfo
│   │   ├── AssemblySubmitDto.cs   # Submit request/response DTOs, UploadUrlEntry, PdcntColumn
│   │   └── OfflineQueueItem.cs    # Offline queue entry with retry tracking
│   ├── Services/
│   │   ├── AppContext.cs          # SwServices — global service locator for WPF (xCAD requires parameterless ctor)
│   │   ├── AuthService.cs         # Login, JWT token management, DPAPI-encrypted local persistence
│   │   ├── PlmApiService.cs       # All HTTP calls with retry (3x), auth header injection, 401→token refresh
│   │   ├── SwDocumentService.cs   # SW COM via xCAD: read properties, recursive BOM traversal, thumbnails
│   │   ├── SyncService.cs         # Offline queue: FIFO processing, exponential backoff, auto-retry timer
│   │   ├── ConfigService.cs       # Load/save appsettings.json and property-map.json
│   │   └── LogService.cs          # Daily rolling trace log with auto-cleanup
│   └── Converters/
│       └── SwPropertyMapper.cs    # SW custom properties → PLM C1-C9 field mappings via property-map.json
├── Views/
│   ├── PlmTaskPane.xaml/.cs       # Main SW task pane: login, assembly info, BOM tree, AI chat, sync status
│   ├── LoginWindow.xaml/.cs       # Standalone login dialog
│   ├── SettingsWindow.xaml/.cs    # Settings dialog (server, sync, AI model params)
│   └── PropertyEditorWindow.xaml/.cs  # Standalone window: BOM tree with dynamic PDCNT columns, check/select
├── Config/
│   ├── appsettings.json           # PlmServer URL, sync settings, log config
│   └── property-map.json          # SW property name → PLM field (C1-C9) mapping, per table
├── Deployment/
│   ├── DebugSetup.ps1             # One-click: clean → build → register → launch SW
│   ├── Register.ps1               # RegAsm register/unregister + SW tab cache clean
│   ├── Unregister.ps1             # Unregister only
│   ├── CleanSwCache.ps1           # Clean SW registry command tab cache
│   ├── FixEncoding.ps1            # Fix source file encoding to UTF-8
│   └── CheckReg.ps1               # Check current COM registration status
└── Resources/                     # Embedded PNG icons for ribbon buttons
```

---

## 3. Architecture

### Dependency Chain

```
PlmSwAddin (entry, lifecycle, command routing)
  ├── SwServices (global static locator — WPF controls need parameterless constructors)
  ├── ConfigService → appsettings.json + property-map.json
  ├── AuthService → DPAPI token.dat
  ├── PlmApiService → AuthService → HttpClient → AIEasyPLM Backend
  ├── SwDocumentService → xCAD ISwApplication → SW COM
  ├── SyncService → PlmApiService + offline-queue.json
  └── SwPropertyMapper → property-map.json
```

### Initialization Flow

```
OnConnect()
  ├─ 1. LogService created
  ├─ 2. ConfigService.Load() — reads appsettings.json + property-map.json
  ├─ 3. AuthService created — loads cached token from DPAPI token.dat
  ├─ 4. PlmApiService, SwDocumentService, SyncService created
  ├─ 5. SwServices.Initialize() — populates global static locator
  ├─ 6. Task pane (PlmTaskPane) created and hosted
  └─ 7. Commands registered: Login, Settings, FileLocation, PropertyEdit, AiDrawing, ExportProperties
```

### Command Routing Pattern

Commands are registered via `RegisterCommandGroup()` which maps enum values to SW ribbon/toolbar/menu items. The `CommandClick` callback matches by title string and dispatches to `OnCommandClick(enum)`.

### Service Locator Pattern

`SwServices` static class holds all service singletons. WPF `UserControl` must have a parameterless constructor (xCAD requirement), so `PlmTaskPane` fetches services from `SwServices` in its parameterless constructor.

---

## 4. Key Flows

### Assembly Submit Flow (Online)

```
1. SwDocumentService.GetBomTree() — recursive tree from active SW doc
2. SwDocumentService.GetFileInfos() — collect .sldprt/.sldasm/.slddrw files
3. PlmApiService.GetUploadUrlsAsync() — POST /api/SwAddin/get-upload-urls
4. PlmApiService.UploadToMinioAsync() — PUT each file to presigned URL
5. SwPropertyMapper.MapBomTree() — SW props → C1-C9 fields via property-map.json
6. PlmApiService.SubmitAssemblyAsync() — POST /api/SwAddin/submit-assembly
   → Backend creates PDMAT + PDMVE + PDDFL + PDDVE + PDPTD + PDBOM in transaction
```

### Offline Queue Fallback

When any upload/submit step fails:
- `SyncService.Enqueue(AssemblySubmitDto)` — serializes to `offline-queue.json`
- Timer checks connectivity every N seconds (default 300s)
- On reconnect, processes queue FIFO with 3 retries, exponential backoff
- `MaxRetries` (default 5) exceeded → item marked as exhausted, needs manual intervention

### Token Lifecycle

```
LoadToken() on startup (DPAPI decrypt from %LocalAppData%\AIEasyPLM\SwAddin\token.dat)
  ↓
GetValidTokenAsync() before every API call
  └─ If expiring within 5 min → RefreshTokenAsync()
       └─ POST /api/Auth/refresh-token → new 2h access token
       └─ On failure → returns null, API call returns default, UI shows login prompt
```

---

## 5. Backend Integration

The SwAddin communicates with the main AIEasyPLM backend (`F:\Code\AIEasyPLM\backend\`) via these endpoints:

| Method | Route | Purpose |
|--------|-------|---------|
| `POST` | `/api/Auth/login` | Login, returns JWT + refresh token |
| `POST` | `/api/Auth/refresh-token` | Refresh expired access token |
| `POST` | `/api/SwAddin/get-upload-urls` | Get MinIO presigned upload URLs |
| `POST` | `/api/SwAddin/submit-assembly` | Submit assembly (transaction: parts + docs + BOM + links) |
| `POST` | `/api/SwAddin/upload-thumbnail` | Upload thumbnail PNG |
| `POST` | `/api/SwAddin/check-duplicate` | Check if part/doc names already exist |
| `GET` | `/api/PDCNT` | Get file-type property column definitions |
| `POST` | `/api/Ai/chat` | AI chat (proxied to LLM) |

Backend DTOs are in `backend/AieasyPlm.Service/Dtos/SwAddinDtos.cs` and the controller at `backend/AieasyPlm.Api/Controllers/SwAddinController.cs`.

**DTO sync warning:** The add-in and backend are different target frameworks (.NET 4.8 vs .NET 8), so DTOs are duplicated manually. When modifying DTOs on either side, update the other side's copy.

---

## 6. Config Files

### appsettings.json (plugin local)

```json
{
  "PlmServer": { "BaseUrl": "http://127.0.0.1:5000", "TimeoutSeconds": 60 },
  "Sync": { "AutoSync": true, "RetryIntervalSeconds": 300, "MaxRetries": 5 },
  "Log": { "Enabled": true, "Level": "Info", "RetainDays": 30 }
}
```

`ConfigService` reads from `{DLL_dir}\Config\` — NOT from `AppDomain.BaseDirectory` (which resolves to SW install dir). On first run, default config is auto-created.

### property-map.json

Maps SolidWorks custom property names to PLM table fields (`C1`–`C9` on `PDMAT`, `PDDFL`):

```json
{
  "PDMAT": { "C1": "SW-Material", "C2": "SW-Mass", "C3": "Description" },
  "PDDFL": { "C1": "SW-LastSavedBy", "C2": "SW-FileSize" }
}
```

`SwPropertyMapper` reads this to build `PropertyMappingItem` lists for submission.

---

## 7. Key Conventions & Constraints

- **xCAD owns COM lifecycle** — never manually `Marshal.ReleaseComObject()` or use raw SW Interop except in `OnExportProperties` (which uses the legacy `SWInteropPDM` VB6 DLL)
- **WPF controls need parameterless constructors** (xCAD requirement) → use `SwServices` static locator
- **DPAPI is machine+user bound** — token.dat cannot be shared across machines/users
- **SW must be closed** before register/unregister operations, or RegAsm will fail
- **Both configurations (Debug/Release)** share the same SW add-in CLSID → only one can be registered at a time
- **DebugSetup.ps1 unregisters both** Debug and Release DLLs before registering the target config
- **Encoding issues**: Some source files may be UTF-8 BOM; `FixEncoding.ps1` handles conversion
- **SW versions 2022-2026**: `CleanSwCache.ps1` / `Unregister.ps1` clean command tab caches for all these registry paths
- **Property editor** dynamically builds WPF `HierarchicalDataTemplate` via `XamlReader.Parse()` to support variable PDCNT columns
- **No test project yet** — the `Tests/` directory is empty
