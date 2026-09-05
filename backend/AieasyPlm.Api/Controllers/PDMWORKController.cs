using System.Diagnostics;
using System.Text.Json;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PDMWORKController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDMWORKController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page=1,[FromQuery] int pageSize=20,[FromQuery] string? keyword=null)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        var q = _ctx.PDMWORK.Where(x => x.Owner == userName).AsQueryable();
        if(!string.IsNullOrEmpty(keyword))
            q = q.Where(x => (x.WorkName!=null&&x.WorkName.Contains(keyword))
                || (x.ObjectClass!=null&&x.ObjectClass.Contains(keyword)));
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.CreateDate)
            .Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PDMWORK>> Get(int id)
    {
        var e = await _ctx.PDMWORK.FindAsync(id);
        return e == null ? ApiResponse<PDMWORK>.Fail("Not found",404) : ApiResponse<PDMWORK>.Ok(e);
    }

    [HttpPost]
    public async Task<ApiResponse<PDMWORK>> Create([FromBody] PDMWORK e)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        e.Creator = userName;
        e.Owner = userName;
        e.CreateDate = DateTime.Now;
        e.State ??= "1";
        var sysDir = await _ctx.ASYS.FirstOrDefaultAsync(a => a.FKey == "SystemWorkPlaceDirLocal");
        e.WorkDir = sysDir?.FValue ?? e.WorkDir ?? "";
        _ctx.PDMWORK.Add(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDMWORK>.Ok(e);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<PDMWORK>> Update(int id, [FromBody] PDMWORK e)
    {
        var x = await _ctx.PDMWORK.FindAsync(id);
        if(x == null) return ApiResponse<PDMWORK>.Fail("Not found",404);
        _ctx.Entry(x).CurrentValues.SetValues(e);
        x.Id = id;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDMWORK>.Ok(x);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var x = await _ctx.PDMWORK.FindAsync(id);
        if(x == null) return ApiResponse<bool>.Fail("Not found",404);
        _ctx.PDMWORK.Remove(x);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    [AllowAnonymous][HttpGet("table-config")]
    public async Task<ApiResponse<TableConfigDto>> GetTableConfig()
    {
        var cols = await _ctx.ACLN.Where(a => a.tablename == "PDMWORK").OrderBy(a => a.displayindex).ToListAsync();
        return ApiResponse<TableConfigDto>.Ok(new TableConfigDto
        {
            TableName = "PDMWORK",
            Columns = cols.Select(c => new ColumnConfigDto
            {
                ColumnName = ToCamel(c.columnname),
                ChName = c.chname ?? c.columnname ?? "",
                DisplayIndex = c.displayindex ?? 0,
                IsVisable = c.isvisable,
                IsReadonly = c.isreadonly,
                IsNotNull = c.IsNotNull ?? false,
                ColWidth = c.colwidth > 0 ? c.colwidth : 120,
                IsFix = c.isfix,
                RuleDisplay = c.RuleDisplay
            }).ToList()
        });
    }

    // ====== 批量创建文档（读磁盘文件 → 入库） ======
    [HttpPost("{id}/create-docs")]
    public async Task<ApiResponse<object>> CreateDocuments(int id, [FromBody] CreateDocDto dto)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        if (string.IsNullOrEmpty(work.WorkDir)) return ApiResponse<object>.Fail("工作目录未设置");

        var userName = User.FindFirst("Account")?.Value ?? "";
        var workFolder = Path.Combine(work.WorkDir, id.ToString());
        var results = new List<object>();

        // 预加载 StorePosition 和 WorkPosition 对应的 PDDIR ID
        int? storeDirId = null, workDirId = null;
        if (!string.IsNullOrEmpty(work.StorePosition))
        {
            var dir = await _ctx.PDDIR.FirstOrDefaultAsync(d => d.DirCode == work.StorePosition);
            storeDirId = dir?.Id;
        }
        if (!string.IsNullOrEmpty(work.WorkPosition))
        {
            var dir = await _ctx.PDDIR.FirstOrDefaultAsync(d => d.DirCode == work.WorkPosition);
            workDirId = dir?.Id;
        }

        foreach (var fullPath in dto.FileNames)
        {
            var cleanPath = fullPath.Replace('/', Path.DirectorySeparatorChar);
            var filePath = Path.Combine(workFolder, cleanPath);
            if (!System.IO.File.Exists(filePath))
            {
                results.Add(new { fileName = fullPath, success = false, error = "文件不存在: " + filePath });
                continue;
            }

            var fileName = Path.GetFileName(fullPath);
            var exists = await _ctx.PDDFL.AnyAsync(x => x.FileName == fileName);
            if (exists)
            {
                results.Add(new { fileName = fullPath, success = false, error = "已存在" });
                continue;
            }

            var fi = new FileInfo(filePath);
            var docClass = !string.IsNullOrEmpty(work.DocumentClass) ? work.DocumentClass : "ISCAD";
            var pdfl = new PDDFL
            {
                FileNo = fileName,
                FileName = fileName,
                FileClassCode = docClass,
                DirCode = work.StorePosition,
                Creator = userName,
                CreateDate = DateTime.Now,
                Updator = userName,
                UpdateDate = DateTime.Now,
                Owner = userName,
                CheckoutStatus = false,
                LastVersion = "A1.0"
            };
            _ctx.PDDFL.Add(pdfl);
            await _ctx.SaveChangesAsync();

            // 创建 PDDIROBJ：存储位置
            if (storeDirId.HasValue)
            {
                _ctx.PDDIROBJ.Add(new PDDIROBJ
                {
                    PDDIRId = storeDirId.Value,
                    ObjectClass = "PDDFL",
                    ObjectId = pdfl.Id,
                    ObjectVersion = "A1.0",
                    Creator = userName,
                    CreateDate = DateTime.Now
                });
            }
            // 创建 PDDIROBJ：工作位置
            if (workDirId.HasValue)
            {
                _ctx.PDDIROBJ.Add(new PDDIROBJ
                {
                    PDDIRId = workDirId.Value,
                    ObjectClass = "PDDFL",
                    ObjectId = pdfl.Id,
                    ObjectVersion = "A1.0",
                    Creator = userName,
                    CreateDate = DateTime.Now
                });
            }
            if (storeDirId.HasValue || workDirId.HasValue)
                await _ctx.SaveChangesAsync();

            byte[] content;
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                content = new byte[fs.Length];
                fs.Read(content, 0, content.Length);
            }
            var pdve = new PDDVE
            {
                PDDFLId = pdfl.Id,
                Version = "A1.0",
                FileName = fileName,
                State = "PDM_STATE1",
                FileContent = content,
                FileSize = (int)fi.Length,
                ThumbnailId = null,
                CreateDate = DateTime.Now,
                Creator = userName
            };
            _ctx.PDDVE.Add(pdve);
            await _ctx.SaveChangesAsync();

            pdfl.LastVersion = pdve.Version;
            await _ctx.SaveChangesAsync();

            results.Add(new { fileName, success = true, dflId = pdfl.Id, dveId = pdve.Id, version = pdve.Version });
        }
        return ApiResponse<object>.Ok(new { results });
    }

    public class CreateDocDto { public List<string> FileNames { get; set; } = new(); }

    // ====== 批量创建零部件 ======
    [HttpPost("{id}/create-parts")]
    public async Task<ApiResponse<object>> CreateParts(int id, [FromBody] CreateDocDto dto)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        if (work.ObjectClass?.ToUpper() != "PDMAT")
            return ApiResponse<object>.Fail("该工作区不是零部件工作区");

        var userName = User.FindFirst("Account")?.Value ?? "";
        var results = new List<object>();
        var partClass = !string.IsNullOrEmpty(work.PartClass) ? work.PartClass : "PDM_MATERIALTYPE2";

        // 预加载 StorePosition 和 WorkPosition 对应的 PDDIR ID
        int? storeDirId = null, workDirId = null;
        if (!string.IsNullOrEmpty(work.StorePosition))
        {
            var dir = await _ctx.PDDIR.FirstOrDefaultAsync(d => d.DirCode == work.StorePosition);
            storeDirId = dir?.Id;
        }
        if (!string.IsNullOrEmpty(work.WorkPosition))
        {
            var dir = await _ctx.PDDIR.FirstOrDefaultAsync(d => d.DirCode == work.WorkPosition);
            workDirId = dir?.Id;
        }

        foreach (var fullPath in dto.FileNames)
        {
            var fileName = Path.GetFileName(fullPath);
            var ext = Path.GetExtension(fileName);
            var ddtp = await _ctx.DDTP.FirstOrDefaultAsync(x => x.Suffix == ext && x.TypeFlag == true);
            if (ddtp == null)
            {
                results.Add(new { fileName = fullPath, success = false, error = $"该类型文件（{ext}）不能创建零部件" });
                continue;
            }

            var pdfl = await _ctx.PDDFL.FirstOrDefaultAsync(x => x.FileName == fileName);
            if (pdfl == null)
            {
                results.Add(new { fileName = fullPath, success = false, error = "请先创建文档对象" });
                continue;
            }
            var pdve = await _ctx.PDDVE.Where(v => v.PDDFLId == pdfl.Id)
                .OrderByDescending(v => v.Id).FirstOrDefaultAsync();
            var docVersion = pdve?.Version ?? "A1.0";

            var existingLink = await _ctx.PDPTD.AnyAsync(x => x.PDDFLId == pdfl.Id);
            if (existingLink)
            {
                results.Add(new { fileName, success = false, error = "该文件已创建了关联零件" });
                continue;
            }

            var partName = Path.GetFileNameWithoutExtension(fileName);
            var nameExists = await _ctx.PDMAT.AnyAsync(x => x.IName == partName);
            if (nameExists)
            {
                results.Add(new { fileName, success = false, error = "已存在同名零部件" });
                continue;
            }

            var code = "P" + DateTime.Now.ToString("yyMMddHHmmssfff");
            var dmatp = new PDMAT
            {
                ICode = code,
                IName = partName,
                IType = partClass,
                DirCode = work.StorePosition,
                Creator = userName,
                CreateDate = DateTime.Now,
                Updator = userName,
                UpdateDate = DateTime.Now,
                Owner = userName,
                CheckoutStatus = false,
                LastVersion = "A1.0"
            };
            _ctx.PDMAT.Add(dmatp);
            await _ctx.SaveChangesAsync();

            // 创建 PDDIROBJ：存储位置
            if (storeDirId.HasValue)
            {
                _ctx.PDDIROBJ.Add(new PDDIROBJ
                {
                    PDDIRId = storeDirId.Value,
                    ObjectClass = "PDMAT",
                    ObjectId = dmatp.Id,
                    ObjectVersion = "A1.0",
                    Creator = userName,
                    CreateDate = DateTime.Now
                });
            }
            // 创建 PDDIROBJ：工作位置
            if (workDirId.HasValue)
            {
                _ctx.PDDIROBJ.Add(new PDDIROBJ
                {
                    PDDIRId = workDirId.Value,
                    ObjectClass = "PDMAT",
                    ObjectId = dmatp.Id,
                    ObjectVersion = "A1.0",
                    Creator = userName,
                    CreateDate = DateTime.Now
                });
            }
            if (storeDirId.HasValue || workDirId.HasValue)
                await _ctx.SaveChangesAsync();

            var dmatpVe = new PDMVE
            {
                PDMATId = dmatp.Id,
                Version = "A1.0",
                State = "PDM_STATE1",
                Creator = userName,
                CreateDate = DateTime.Now
            };
            _ctx.PDMVE.Add(dmatpVe);
            await _ctx.SaveChangesAsync();

            dmatp.LastVersion = dmatpVe.Version;
            await _ctx.SaveChangesAsync();

            var pdptd = new PDPTD
            {
                PDMATId = dmatp.Id,
                PDMATVersion = "A1.0",
                PDDFLId = pdfl.Id,
                PDDFLVersion = docVersion,
                PDMVEId = dmatpVe.Id,
                PDDVEId = pdve?.Id,
                DocName = fileName,
                CreateDate = DateTime.Now,
                Creator = userName,
                PartDocType = "MANUAL"
            };
            _ctx.PDPTD.Add(pdptd);
            await _ctx.SaveChangesAsync();

            results.Add(new { fileName, success = true, dmatpId = dmatp.Id, dmveId = dmatpVe.Id, code });
        }
        return ApiResponse<object>.Ok(new { results });
    }

    // ====== 文件管理（服务端磁盘） ======

    [HttpPost("{id}/files")]
    public async Task<ApiResponse<object>> UploadFiles(int id, List<IFormFile> files, [FromForm] string? subPath = null)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        if (string.IsNullOrEmpty(work.WorkDir)) return ApiResponse<object>.Fail("工作目录未设置");

        var baseFolder = ResolveWorkPath(work, subPath) ?? GetWorkFolder(work);
        if (!Directory.Exists(baseFolder)) Directory.CreateDirectory(baseFolder);

        var uploaded = new List<string>();
        foreach (var file in files)
        {
            var destPath = Path.Combine(baseFolder, file.FileName);
            var destDir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                Directory.CreateDirectory(destDir);
            using (var stream = new FileStream(destPath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }
            var fileInfo = new FileInfo(destPath);
            if (fileInfo.IsReadOnly) fileInfo.IsReadOnly = false;
            uploaded.Add(file.FileName);
        }
        return ApiResponse<object>.Ok(new { uploaded, folder = baseFolder });
    }

    [HttpPost("{id}/files/folder")]
    public async Task<ApiResponse<object>> UploadFolder(int id, List<IFormFile> files, [FromForm] string? subPath = null)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        if (string.IsNullOrEmpty(work.WorkDir)) return ApiResponse<object>.Fail("工作目录未设置");

        var baseFolder = ResolveWorkPath(work, subPath) ?? GetWorkFolder(work);
        if (!Directory.Exists(baseFolder)) Directory.CreateDirectory(baseFolder);

        var uploaded = new List<string>();
        foreach (var file in files)
        {
            var relPath = file.FileName;
            if (string.IsNullOrEmpty(relPath)) relPath = Path.GetFileName(file.FileName);
            var destPath = Path.Combine(baseFolder, relPath);
            var destDir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                Directory.CreateDirectory(destDir);
            using (var stream = new FileStream(destPath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }
            var fileInfo = new FileInfo(destPath);
            if (fileInfo.IsReadOnly) fileInfo.IsReadOnly = false;
            uploaded.Add(relPath);
        }
        return ApiResponse<object>.Ok(new { uploaded, folder = baseFolder });
    }

    [HttpGet("{id}/files")]
    public async Task<ApiResponse<object>> ScanFiles(int id, [FromQuery] string? subPath = null)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        if (string.IsNullOrEmpty(work.WorkDir))
            return ApiResponse<object>.Ok(new { items = Array.Empty<object>(), folder = "", message = "工作目录未设置" });

        var workFolder = ResolveWorkPath(work, subPath);
        if (workFolder == null) return ApiResponse<object>.Fail("无效的路径");
        if (!Directory.Exists(workFolder))
            return ApiResponse<object>.Ok(new { items = Array.Empty<object>(), folder = workFolder, message = "目录不存在" });

        var items = new List<object>();
        foreach (var dir in Directory.GetDirectories(workFolder))
        {
            var di = new DirectoryInfo(dir);
            items.Add(new { name = di.Name, type = "dir", size = 0L, lastWrite = di.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss") });
        }
        foreach (var file in Directory.GetFiles(workFolder))
        {
            var fi = new FileInfo(file);
            if (fi.Name.StartsWith("~$")) continue;
            items.Add(new { name = fi.Name, type = "file", size = fi.Length, lastWrite = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss") });
        }
        return ApiResponse<object>.Ok(new { items, folder = workFolder });
    }

    private string GetWorkFolder(PDMWORK work) => Path.Combine(work.WorkDir!, work.Id.ToString());

    private string? ResolveWorkPath(PDMWORK work, string? subPath)
    {
        var basePath = GetWorkFolder(work);
        if (string.IsNullOrEmpty(subPath)) return basePath;
        var clean = subPath.Replace('\\', '/').Trim('/');
        if (clean.Contains("..")) return null;
        return Path.Combine(basePath, clean);
    }

    [HttpPut("{id}/files/rename")]
    public async Task<ApiResponse<object>> RenameFile(int id, [FromBody] RenameFileDto dto)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        if (string.IsNullOrEmpty(work.WorkDir)) return ApiResponse<object>.Fail("工作目录未设置");
        if (string.IsNullOrEmpty(dto.OldName) || string.IsNullOrEmpty(dto.NewName))
            return ApiResponse<object>.Fail("文件名不能为空");
        if (dto.OldName.Contains("..") || dto.NewName.Contains(".."))
            return ApiResponse<object>.Fail("无效的文件名");

        var workFolder = ResolveWorkPath(work, dto.SubPath);
        if (workFolder == null) return ApiResponse<object>.Fail("无效的路径");
        var oldPath = Path.Combine(workFolder, dto.OldName);
        var newPath = Path.Combine(workFolder, dto.NewName);

        if (!System.IO.File.Exists(oldPath) && !Directory.Exists(oldPath))
            return ApiResponse<object>.Fail("文件不存在");
        if (System.IO.File.Exists(newPath) || Directory.Exists(newPath))
            return ApiResponse<object>.Fail("目标文件名已存在");

        if (dto.IsDir) Directory.Move(oldPath, newPath);
        else System.IO.File.Move(oldPath, newPath);

        return ApiResponse<object>.Ok(new { oldName = dto.OldName, newName = dto.NewName });
    }

    [HttpGet("{id}/files/delete")]
    public async Task<ApiResponse<object>> DeleteFileGet(int id, [FromQuery] string path, [FromQuery] bool isDir = false)
    {
        return await DeleteFileInternal(id, path, isDir);
    }

    [HttpDelete("{id}/files")]
    public async Task<ApiResponse<object>> DeleteFile(int id, [FromQuery] string path, [FromQuery] bool isDir = false)
    {
        return await DeleteFileInternal(id, path, isDir);
    }

    private async Task<ApiResponse<object>> DeleteFileInternal(int id, string path, bool isDir)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        if (string.IsNullOrEmpty(work.WorkDir)) return ApiResponse<object>.Fail("工作目录未设置");
        if (string.IsNullOrEmpty(path) || path.Contains(".."))
            return ApiResponse<object>.Fail("无效的路径");

        var fullPath = Path.Combine(GetWorkFolder(work), path.Replace('/', Path.DirectorySeparatorChar));

        try
        {
            if (isDir)
            {
                if (!Directory.Exists(fullPath)) return ApiResponse<object>.Fail("文件夹不存在: " + path);
                foreach (var f in Directory.GetFiles(fullPath, "*", SearchOption.AllDirectories))
                {
                    var fa = System.IO.File.GetAttributes(f);
                    if ((fa & FileAttributes.ReadOnly) != 0)
                        System.IO.File.SetAttributes(f, fa & ~FileAttributes.ReadOnly);
                }
                Directory.Delete(fullPath, true);
            }
            else
            {
                if (!System.IO.File.Exists(fullPath)) return ApiResponse<object>.Fail("文件不存在: " + path);
                var fa = System.IO.File.GetAttributes(fullPath);
                if ((fa & FileAttributes.ReadOnly) != 0)
                    System.IO.File.SetAttributes(fullPath, fa & ~FileAttributes.ReadOnly);
                System.IO.File.Delete(fullPath);
            }
            return ApiResponse<object>.Ok(new { path });
        }
        catch (Exception ex)
        {
            return ApiResponse<object>.Fail("删除失败: " + ex.Message);
        }
    }

    [HttpGet("{id}/files/open")]
    public async Task<ApiResponse<object>> OpenFile(int id, [FromQuery] string name, [FromQuery] string? subPath = null)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        if (string.IsNullOrEmpty(work.WorkDir)) return ApiResponse<object>.Fail("工作目录未设置");
        if (string.IsNullOrEmpty(name) || name.Contains(".."))
            return ApiResponse<object>.Fail("无效的文件名");

        var workFolder = ResolveWorkPath(work, subPath);
        if (workFolder == null) return ApiResponse<object>.Fail("无效的路径");
        var fullPath = Path.Combine(workFolder, name);
        if (!System.IO.File.Exists(fullPath)) return ApiResponse<object>.Fail("文件不存在");

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = fullPath,
                UseShellExecute = true
            });
            return ApiResponse<object>.Ok(new { name, path = fullPath });
        }
        catch (Exception ex)
        {
            return ApiResponse<object>.Fail("无法打开文件: " + ex.Message);
        }
    }

    public class RenameFileDto
    {
        public string OldName { get; set; } = "";
        public string NewName { get; set; } = "";
        public bool IsDir { get; set; }
        public string? SubPath { get; set; }
    }

    // ====== 移动 / 复制 / 修改存储位置 ======

    public class ObjectRefDto
    {
        public string ObjectClass { get; set; } = "";
        public int ObjectId { get; set; }
        public string? ObjectVersion { get; set; }
    }

    public class ObjectOperationDto
    {
        public int PddirId { get; set; }
        public List<ObjectRefDto> ObjectIds { get; set; } = new();
    }

    [HttpPost("{id}/move-objects")]
    public async Task<ApiResponse<object>> MoveObjects(int id, [FromBody] ObjectOperationDto dto)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        var userName = User.FindFirst("Account")?.Value ?? "";
        var moved = 0;
        foreach (var obj in dto.ObjectIds)
        {
            var existing = await _ctx.PDDIROBJ
                .Where(x => x.ObjectClass == obj.ObjectClass && x.ObjectId == obj.ObjectId)
                .ToListAsync();
            _ctx.PDDIROBJ.RemoveRange(existing);
            _ctx.PDDIROBJ.Add(new PDDIROBJ
            {
                PDDIRId = dto.PddirId,
                ObjectClass = obj.ObjectClass,
                ObjectId = obj.ObjectId,
                ObjectVersion = obj.ObjectVersion ?? "A1.0",
                Creator = userName,
                CreateDate = DateTime.Now
            });
            moved++;
        }
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { moved });
    }

    [HttpPost("{id}/copy-objects")]
    public async Task<ApiResponse<object>> CopyObjects(int id, [FromBody] ObjectOperationDto dto)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        var userName = User.FindFirst("Account")?.Value ?? "";
        var copied = 0;
        foreach (var obj in dto.ObjectIds)
        {
            _ctx.PDDIROBJ.Add(new PDDIROBJ
            {
                PDDIRId = dto.PddirId,
                ObjectClass = obj.ObjectClass,
                ObjectId = obj.ObjectId,
                ObjectVersion = obj.ObjectVersion ?? "A1.0",
                Creator = userName,
                CreateDate = DateTime.Now
            });
            copied++;
        }
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { copied });
    }

    [HttpPost("{id}/change-storage")]
    public async Task<ApiResponse<object>> ChangeStorage(int id, [FromBody] ObjectOperationDto dto)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        var changed = 0;
        foreach (var obj in dto.ObjectIds)
        {
            if (obj.ObjectClass == "PDDFL")
            {
                var doc = await _ctx.PDDFL.FindAsync(obj.ObjectId);
                if (doc != null) { doc.DirCode = dto.PddirId.ToString(); changed++; }
            }
            else if (obj.ObjectClass == "PDMAT")
            {
                var part = await _ctx.PDMAT.FindAsync(obj.ObjectId);
                if (part != null) { part.DirCode = dto.PddirId.ToString(); changed++; }
            }
        }
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { changed });
    }

    private static string ToCamel(string? s) =>
        string.IsNullOrEmpty(s) ? "" : JsonNamingPolicy.CamelCase.ConvertName(s);

    /// <summary>多编码尝试解码文件内容（UTF-8 → BOM → GBK → Default）</summary>
    private static string DecodeAuto(byte[] raw)
    {
        // 1. BOM 检测
        if (raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF)
            return System.Text.Encoding.UTF8.GetString(raw, 3, raw.Length - 3);
        if (raw.Length >= 2 && raw[0] == 0xFF && raw[1] == 0xFE)
            return System.Text.Encoding.Unicode.GetString(raw, 2, raw.Length - 2);
        if (raw.Length >= 2 && raw[0] == 0xFE && raw[1] == 0xFF)
            return System.Text.Encoding.BigEndianUnicode.GetString(raw, 2, raw.Length - 2);

        // 2. UTF-8 解码
        var utf8 = System.Text.Encoding.UTF8.GetString(raw);
        if (!utf8.Contains('�')) return utf8;

        // 3. GBK (936)
        try { return System.Text.Encoding.GetEncoding(936).GetString(raw); } catch { }

        // 4. 系统默认
        return System.Text.Encoding.Default.GetString(raw);
    }

    // ====== 结构文件读取（WorkDir 为共享目录时后端可访问） ======

    [HttpGet("{id}/structure")]
    public async Task<ApiResponse<object>> GetStructure(int id)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        if (string.IsNullOrEmpty(work.WorkDir)) return ApiResponse<object>.Ok(new { content = "", exists = false });

        var path = Path.Combine(work.WorkDir, id.ToString(), "DocumentStructure", "Structure.txt");
        if (!System.IO.File.Exists(path)) return ApiResponse<object>.Ok(new { content = "", exists = false });

        var raw = await System.IO.File.ReadAllBytesAsync(path);
        var content = DecodeAuto(raw);
        return ApiResponse<object>.Ok(new { content, exists = true });
    }

    // ====== 更新属性（前端解析结构文件 + PDCNT 映射 → 后端仅验证 ACLN 并执行 DB UPDATE） ======

    /// <summary>
    /// 前端已完成 PDCNT 映射计算，发送字段更新列表 [{column, value}]。
    /// 后端验证 ACLN 列名后执行 UPDATE，不依赖服务端文件系统。
    /// PV_ 前缀表示更新 PDMVE（零部件版本表），无前缀更新主表（PDDFL/PDMAT）。
    /// </summary>
    [HttpPost("{id}/update-properties")]
    public async Task<ApiResponse<object>> UpdateProperties(int id, [FromBody] UpdatePropertiesDto dto)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);

        if (dto.Updates.Count == 0)
            return ApiResponse<object>.Fail("没有要更新的字段");

        string tableName;
        if (dto.ObjectClass == "PDDFL")
        {
            tableName = "PDDFL";
            var doc = await _ctx.PDDFL.FindAsync(dto.ObjectId);
            if (doc == null) return ApiResponse<object>.Fail("文档不存在", 404);
        }
        else if (dto.ObjectClass == "PDMAT")
        {
            tableName = "PDMAT";
            var part = await _ctx.PDMAT.FindAsync(dto.ObjectId);
            if (part == null) return ApiResponse<object>.Fail("零部件不存在", 404);
        }
        else
        {
            return ApiResponse<object>.Fail("不支持的对象类型: " + dto.ObjectClass);
        }

        var validColumns = await _ctx.ACLN
            .Where(a => a.tablename == tableName && a.columnname != null)
            .Select(a => a.columnname!)
            .ToListAsync();

        var dmveColumns = dto.ObjectClass == "PDMAT"
            ? await _ctx.ACLN.Where(a => a.tablename == "PDMVE" && a.columnname != null)
                .Select(a => a.columnname!).ToListAsync()
            : new List<string>();

        var userName = User.FindFirst("Account")?.Value ?? "";
        var updated = 0;

        foreach (var update in dto.Updates)
        {
            if (string.IsNullOrEmpty(update.Column) || string.IsNullOrEmpty(update.Value))
                continue;

            if (update.Column.StartsWith("PV_"))
            {
                if (dto.ObjectClass != "PDMAT") continue;
                var col = update.Column[3..];
                if (!dmveColumns.Any(c => c.Equals(col, StringComparison.OrdinalIgnoreCase)))
                    continue;
                var safeCol = dmveColumns.First(c => c.Equals(col, StringComparison.OrdinalIgnoreCase));
                var latestDmve = await _ctx.PDMVE
                    .Where(v => v.PDMATId == dto.ObjectId)
                    .OrderByDescending(v => v.Id)
                    .FirstOrDefaultAsync();
                if (latestDmve != null)
                {
                    await _ctx.Database.ExecuteSqlRawAsync(
                        $"UPDATE pdmve SET \"{safeCol}\" = {{0}} WHERE \"Id\" = {{1}}",
                        update.Value, latestDmve.Id);
                    updated++;
                }
            }
            else
            {
                if (!validColumns.Any(c => c.Equals(update.Column, StringComparison.OrdinalIgnoreCase)))
                    continue;
                var safeCol = validColumns.First(c => c.Equals(update.Column, StringComparison.OrdinalIgnoreCase));
                await _ctx.Database.ExecuteSqlRawAsync(
                    $"UPDATE {tableName.ToLowerInvariant()} SET \"{safeCol}\" = {{0}}, \"Updator\" = {{1}}, \"UpdateDate\" = {{2}} WHERE \"Id\" = {{3}}",
                    update.Value, userName, DateTime.Now, dto.ObjectId);
                updated++;
            }
        }

        if (updated == 0)
            return ApiResponse<object>.Fail("未找到可更新的字段（列名验证未通过或值为空）");

        return ApiResponse<object>.Ok(new { updated });
    }
}
