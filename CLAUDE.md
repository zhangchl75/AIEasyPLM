# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Development Commands

### Frontend (`AIEasyPLM/`)

```bash
cd AIEasyPLM
pnpm dev              # Start dev server (Vite, port from .env, proxies /api → localhost:5000)
pnpm build            # Production build
pnpm typecheck        # TypeScript + vue-tsc (no emit)
pnpm lint             # ESLint + Prettier + Stylelint (all with --fix)
pnpm lint:eslint      # ESLint only
```

### Backend (`backend/`)

```bash
cd backend
dotnet run --project AieasyPlm.Api          # Run API server (http://localhost:5000, Swagger at /swagger)
dotnet build                                  # Build entire solution
dotnet test                                   # Test (no test project yet)
```

### Running Together

1. Start backend: `cd backend && dotnet run --project AieasyPlm.Api`
2. Start frontend: `cd AIEasyPLM && pnpm dev`
3. Open the Vite dev URL (default `http://localhost:8848`); API calls under `/api` are proxied to backend.

---

## 1. Tech Stack

| Layer | Technology |
|-------|------------|
| Backend | .NET 8 WebAPI + EF Core (Npgsql PostgreSQL) + AutoMapper 12 |
| Frontend | Vue 3.5 + Vite 7 + Element Plus 2.11 + TypeScript (strict: false) |
| State | Pinia 3 |
| Auth | JWT (HmacSha256, 2h expiry) |
| Storage | MinIO (referenced but not yet integrated; currently local filesystem) |
| Package Manager | pnpm >= 9 |

---

## 2. Project Structure

```
AIEasyPLM/
├── AIEasyPLM/              # Vue3 frontend (pure-admin-thin template)
│   ├── src/
│   │   ├── router/modules/ # Route definitions — auto-discovered via import.meta.glob
│   │   ├── api/            # HTTP API modules (one file per DB entity, e.g. pddir.ts, ausr.ts)
│   │   ├── views/          # Page components, mirror router module structure
│   │   ├── store/modules/  # Pinia stores (user, permission, app, settings, multiTags)
│   │   ├── layout/         # Layout shell + hooks + sub-components
│   │   ├── components/     # Shared components (AttachmentPanel, ReColumnSetting, etc.)
│   │   ├── utils/http/     # Axios wrapper (PureHttp) with token refresh queue
│   │   ├── utils/auth.ts   # Token CRUD + hasPerms()
│   │   ├── utils/camelCase.ts  # .NET PascalCase ↔ camelCase conversion
│   │   └── directives/     # v-auth, v-perms, v-copy, v-longpress, v-ripple
│   ├── build/              # Vite plugins, CDN config, build info
│   ├── mock/               # Mock server (not actively used)
│   ├── types/              # Global TS declarations
│   └── vite.config.ts      # Proxy /api → localhost:5000, path aliases
├── backend/
│   ├── AieasyPlm.Api/          # Controllers + Program.cs + config files
│   ├── AieasyPlm.Domain/       # EF Core entities (30+ tables, [Table]/[Column] attributes)
│   ├── AieasyPlm.Infrastructure/ # JwtHelper (singleton)
│   ├── AieasyPlm.Repository/   # PlmDbContext + BaseRepository<T> + 3 typed repos
│   └── AieasyPlm.Service/      # DTOs + AutoMapper profile + 3 service implementations
├── SwAddIn/                # SolidWorks add-in (.NET Framework 4.8 + xCAD.NET + WPF)
│   └── AieasyPlm.SwAddin/  #   Shares backend; see its own CLAUDE.md for details
├── sql/                    # Database SQL scripts
├── IMG/                    # Reference screenshots/images
├── PLMre.txt               # Legacy PLM requirement doc
├── record.txt              # Feature implementation log
└── winform.txt             # Legacy WinForms architecture notes
```

### Backend Dependency Chain

```
Api → Service + Infrastructure → Repository → Domain
```

---

## 3. Backend Architecture

### Partial Layering — Important Context

The Repository and Service layers are **only fully implemented for 3 entities**: AUSR (user), ACLN (column config), ADIC (dictionary). These are the "proper" pattern:

```
Controller → IService → IRepository → PlmDbContext
```

The remaining **~25 entities** inject `PlmDbContext` directly in controllers and write EF Core queries inline, **bypassing both Repository and Service layers**. This is intentional — the project is mid-transition. When adding new features, follow the layered pattern (Service + Repository); when modifying existing direct-DbContext controllers, match the existing style for consistency.

### Program.cs Key Configuration

- **DB**: `dbconfig.json` loaded via `AddJsonFile` — keeps PostgreSQL password out of `appsettings.json`. `Npgsql.EnableLegacyTimestampBehavior` switch is ON (DB date columns are `timestamp without time zone`; `DateTime.Now` maps directly, no UTC Kind enforcement)
- **JWT**: Symmetric key from `appsettings.json` (`Jwt:Key`), `JwtHelper` registered as singleton
- **AutoMapper**: Profile at `AieasyPlm.Service/Mapper/AutoMapperProfile.cs`
- **CORS**: "AllowVue" policy — localhost/127.0.0.1 with any header/method
- **Exception handling**: Inline middleware in Program.cs — returns JSON `{ message, stackTrace }`
- **JSON**: Custom `DateTimeJsonConverter` added to controllers — accepts 10 date formats

### Controller Patterns

**Category A — Layered (Service + Repo):** `AuthController`, `AUSRController`, `ADICController`

**Category B — DbContext-direct (most controllers):** `PDDIRController`, `PDMATController`, `PDBOMController`, `PDDFLController`, `PDDVEController`, `PDMWORKController`, etc.

All controllers return `ApiResponse<T>` envelope:
```csharp
// Success: ApiResponse.Ok(data)         → { code: 200, message: "Success", data: ... }
// Failure: ApiResponse.Fail("msg")      → { code: 400, message: "msg", data: null }
```

### ACLN Table-Config Endpoint Pattern

Every list-page controller exposes `GET /api/{controller}/table-config`. This endpoint queries the `ACLN` table for columns where `tablename = '{TableName}'`, returning `TableConfigDto { TableName, Columns: ColumnConfigDto[] }`. The frontend uses this to dynamically render columns, edit forms, and validation rules.

Several controllers also include a private `ImportColumnsFromSchema()` method that reads PostgreSQL `information_schema.columns` (using `col_description()` for column comments, `table_schema='public'`, `table_name=LOWER(...)`) and auto-populates missing columns into ACLN. This is called on every `table-config` request. **This method is duplicated across many controllers** — if modifying it, update all copies.

### REST API Conventions

```
GET    /api/{Entity}?page=1&pageSize=20&keyword=    → PagedResult<T>
GET    /api/{Entity}/{id}                            → Single T
POST   /api/{Entity}                                 → Created T
PUT    /api/{Entity}/{id}                            → Updated T
DELETE /api/{Entity}/{id}                            → bool
GET    /api/{Entity}/table-config                    → TableConfigDto
PATCH  /api/ACLN/{id}                                → Column visibility toggle
```

---

## 4. Frontend Architecture

### Route System

Routes are defined in `src/router/modules/*.ts` and **auto-discovered** via `import.meta.glob`. To add a new top-level menu, create a file in `router/modules/`:

```ts
const Layout = () => import("@/layout/index.vue");
export default {
  path: "/mymodule", name: "MyModule", component: Layout,
  meta: { icon: "ep/goods", title: "我的模块", rank: 50 },
  children: [
    { path: "/mymodule/list", name: "MyModuleList",
      component: () => import("@/views/mymodule/list/index.vue"),
      meta: { title: "列表", showLink: true, keepAlive: true } },
  ]
} satisfies RouteConfigsTable;
```

- Routes are sorted by `meta.rank`, then flattened to max 2 levels (for keep-alive compatibility).
- `meta.roles` filters menu visibility; `meta.keepAlive: true` enables tab caching.
- `remaining.ts` holds non-menu routes: `/login`, error pages, redirects.

### API Module Pattern

Each backend entity gets a file in `src/api/`. Standard structure:

```ts
import { http } from "@/utils/http";

// DTOs
export interface EntityDto { id: number; name: string; /* ... */ }
export interface ApiResponse<T> { code: number; message: string; data: T; }
export interface PagedResult<T> { items: T[]; total: number; page: number; pageSize: number; }

// CRUD
export function getTableConfig() { return http.get<ApiResponse<TableConfig>>("/api/ENTITY/table-config"); }
export function getList(params: any) { return http.get<ApiResponse<PagedResult<EntityDto>>>("/api/ENTITY", { params }); }
export function getById(id: number) { return http.get<ApiResponse<EntityDto>>(`/api/ENTITY/${id}`); }
export function create(data: EntityDto) { return http.request<ApiResponse<EntityDto>>("post", "/api/ENTITY", { data }); }
export function update(id: number, data: EntityDto) { return http.request<ApiResponse<EntityDto>>("put", `/api/ENTITY/${id}`, { data }); }
export function remove(id: number) { return http.request<ApiResponse<boolean>>("delete", `/api/ENTITY/${id}`); }
```

API module files are named by backend table abbreviation: `pddir.ts` (PDDIR), `pdmat.ts` (PDMAT), `ausr.ts` (AUSR), `ptask.ts` (PTASK), etc.

### HTTP Layer

The `PureHttp` class (`src/utils/http/index.ts`) wraps Axios with:
- **Request interceptor**: Attaches `Authorization: Bearer <token>` from cookies
- **401 handling**: Locks (`isRefreshing`), calls refresh token API, replays queued requests
- **Response interceptor**: Unwraps `response.data` automatically
- Singleton exported as `http`

### ACLN-Driven UI (Common to All List Pages)

Every list page in `src/views/` follows the same pattern:

1. **On mount**: `loadTableConfig()` → `GET /api/{Entity}/table-config` → renders columns dynamically
2. **Search**: Resets page to 1, fetches with filter params
3. **Create/Edit dialog**: Renders form fields from ACLN config, respects `isreadonly`, `IsNotNull`, `defaultValue`
4. **Column settings**: `ReColumnSetting` component toggles visibility via `PATCH /api/ACLN/:id`
5. **CamelCase conversion**: Uses `toCamelKeys()` from `@/utils/camelCase` to normalize backend PascalCase responses

### .NET CamelCase Compatibility

The backend serializes to camelCase. The frontend utility `camelName()` in `src/utils/camelCase.ts` implements .NET's specific rules (e.g., `"ID"` → `"id"`, not `"iD"`). Use `toCamelKeys()` for API responses and `toPascalKeys()` for request payloads.

### Permission System

- **Page level**: `route.meta.roles` array checked against `userStore.roles` — controls menu visibility
- **Button level**: Two directives — `v-auth` (checks route meta auths) and `v-perms` (checks user permissions from login)
- Components: `<Auth>` and `<Perms>` provide the same declaratively

---

## 5. ACLN-Driven UI Rules (from PLMre.txt §7)

1. List columns: only show rows from `ACLN` where `isvisable=1` and `tablename={table}`, ordered by `displayindex`
2. Edit forms: only show fields that exist in ACLN. `isreadonly=1` = readonly, `IsNotNull=1` = required (backend must also validate), `IsNeed=1` = cannot delete from ACLN config
3. Column width: from ACLN `colwidth`, default 100
4. Default values: when creating new records, auto-fill from ACLN `defaultValue` if field is empty
5. Backend PascalCase → frontend camelCase conversion required

---

## 6. Creator/CreateDate Auto-Fill

All tables with `Creator`/`CreateDate` columns: backend auto-fills `Creator = current user account`, `CreateDate = DateTime.Now` on INSERT. Same for `Updator`/`UpdateDate` on UPDATE.

---

## 7. Document Creation Flow (PDDFL + PDDVE + PDDIROBJ)

```
POST /api/PDDFL/with-file (FormData)
  ├─ 1. INSERT PDDFL (duplicate FileName check)
  ├─ 2. INSERT PDDVE (State=PDM_STATE1, Version=A1.0)
  ├─ 3. INSERT PDDIROBJ (ObjectClass=PDDFL, ObjectVersion=A1.0)
  └─ Transaction: any step fails → full rollback
```

Part creation (`PDMAT + PDMVE + PDPTD`) follows the same transactional pattern. File extension must match `DDTP` with `TypeFlag=1`; otherwise reject.

---

## 8. Key Domain Tables

| Table | Purpose | Key Pattern |
|-------|---------|-------------|
| `PDDFL` / `PDDVE` | Document master + version | Int PK identity |
| `PDMAT` / `PDMVE` | Part master + version | Int PK identity |
| `PDDIR` / `PDDIROBJ` | Product tree nodes + object placement | Int PK / composite |
| `PDBOM` | Product BOM structure | Int PK identity |
| `PDPTD` | Document-Part association | Int PK identity |
| `PDMWORK` | Workspace metadata (file position, class) | Int PK identity |
| `ACLN` | Column display/visibility/editability config | Int PK identity (40+ cols) |
| `ADIC` | Data dictionary (types, classes, codes) | String PK (DicCode) |
| `AUSR` | User accounts | String PK (Account) |
| `HDEP` / `HEMP` | Department / Employee | String PK |
| `DDCL` / `DDTP` | Document classification / file type | String PK |
| `PTASK` | Project tasks | Int PK identity |
| `PLOG` | Operation logs | Int PK identity |
| Views | `PDDIROBJVIEW`, `PDBOMViewForPDDFL`, `PDBOMViewForPDMAT`, `PDPTDViewForPDDFL`, `PDPTDViewForPDMAT`, `PVersionView` | Excluded from migrations |

---

## 9. Configuration Files

| File | Location | Purpose |
|------|----------|---------|
| `dbconfig.json` | `backend/AieasyPlm.Api/` | PostgreSQL connection string (gitignored) |
| `work_config.json` | `backend/AieasyPlm.Api/bin/` | Workspace root path, managed at runtime |
| `appsettings.json` | `backend/AieasyPlm.Api/` | JWT key/issuer/audience, logging |
| `.env.development` | `AIEasyPLM/` | Vite port, API base URL, app title |
| `platform-config.json` | `AIEasyPLM/public/` | Runtime frontend config (fetched on startup) |

---

## 10. Key Patterns & Conventions

- **Naming**: Tables/columns use legacy PascalCase abbreviations (PD = Product Data, DD = Data Dictionary, HD = HR Department, HE = HR Employee, PT = Project Task, PL = Product Log)
- **Generic columns**: `PDMAT` has `C1`–`C9` nullable string columns for custom attributes
- **View entities**: Always marked `ExcludeFromMigrations()` in `PlmDbContext.OnModelCreating`
- **Checkout status**: `CheckoutStatus = false` means "checked in", `true` means "checked out"
- **Initial version**: Documents and parts always start at `"A1.0"`
- **No password hashing**: `AuthService` compares passwords in plain text (acknowledged as TODO)
- **No test project**: Test infrastructure not yet set up
- **Raw ADO.NET**: `ACLNController` and view controllers use the EF Core `DbConnection` to query PostgreSQL `information_schema.columns`
- **PostgreSQL identifier casing**: physical table names are all lowercase (globally lowercased in `PlmDbContext.OnModelCreating`); column names keep original mixed case and are quoted. Raw SQL must double-quote mixed-case column names (e.g. `"CreateDate"`) and use lowercase/unquoted table names
- **PostgreSQL migration fix scripts**: `sql/pg_fix_identity.sql` (rebuild identity on int PKs — MySQL AUTO_INCREMENT was not converted), `sql/pg_fix_acln_null.sql` (repair NULL `tablename` rows in ACLN), `sql/pg_fix_reindex.sql` (REINDEX + VACUUM ANALYZE)
