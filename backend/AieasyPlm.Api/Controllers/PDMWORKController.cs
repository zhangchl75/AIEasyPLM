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

    // 批量创建文档对象
    [HttpPost("{id}/create-docs")]
    public async Task<ApiResponse<object>> CreateDocuments(int id, [FromBody] CreateDocDto dto)
    {
        var work = await _ctx.PDMWORK.FindAsync(id);
        if (work == null) return ApiResponse<object>.Fail("工作区不存在", 404);
        if (string.IsNullOrEmpty(work.WorkDir)) return ApiResponse<object>.Fail("工作目录未设置");

        var userName = User.FindFirst("Account")?.Value ?? "";
        var workFolder = Path.Combine(work.WorkDir, id.ToString());
        var results = new List<object>();

        foreach (var fullPath in dto.FileNames)
        {
            // 支持子目录：fullPath = "sub/file.dwg"
            var cleanPath = fullPath.Replace('/', Path.DirectorySeparatorChar);
            var filePath = Path.Combine(workFolder, cleanPath);
            if (!System.IO.File.Exists(filePath))
            {
                results.Add(new { fileName = fullPath, success = false, error = "文件不存在: " + filePath });
                continue;
            }

            var fileName = Path.GetFileName(fullPath); // 仅文件名
            var exists = await _ctx.PDDFL.AnyAsync(x => x.FileName == fileName);
            if (exists)
            {
                results.Add(new { fileName = fullPath, success = false, error = "已存在" });
                continue;
            }

            var fi = new FileInfo(filePath);
            // ① 插入 PDDFL 文档主表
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

            // ② 读取文件内容，插入 PDDVE 版本表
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
                ThumbnailId = null, // 缩略图通过 PDMATH 附件表上传后回填
                CreateDate = DateTime.Now,
                Creator = userName
            };
            _ctx.PDDVE.Add(pdve);
            await _ctx.SaveChangesAsync();

            // ③ 反写主表 LastVersion
            pdfl.LastVersion = pdve.Version;
            await _ctx.SaveChangesAsync();

            results.Add(new { fileName, success = true, dflId = pdfl.Id, dveId = pdve.Id, version = pdve.Version });
        }
        return ApiResponse<object>.Ok(new { results });
    }
    private static byte[]? GenerateThumbnail(string filePath)
    {
        try
        {
            // 仅对常见图片使用 System.Drawing，避免 Shell API 不稳定
            var ext = Path.GetExtension(filePath).ToUpper();
            if (ext is ".PNG" or ".JPG" or ".JPEG" or ".BMP" or ".GIF")
            {
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read);
#pragma warning disable CA1416 // 仅在 Windows 上支持 System.Drawing API
                using var img = System.Drawing.Image.FromStream(fs);
                var thumb = img.GetThumbnailImage(200, 200, () => false, IntPtr.Zero);
                using var ms = new MemoryStream();
                thumb.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
#pragma warning restore CA1416
                return ms.ToArray();
            }
            return null;
        }
        catch { return null; }
    }

    public class CreateDocDto { public List<string> FileNames { get; set; } = new(); }

    // 批量创建零部件对象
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

        foreach (var fullPath in dto.FileNames)
        {
            var fileName = Path.GetFileName(fullPath); // 仅文件名（去除子目录路径）
            // ⑤ 依据文件扩展名查询 DDTP 表 TypeFlag=1，判断是否允许创建零部件
            var ext = Path.GetExtension(fileName);
            var ddtp = await _ctx.DDTP.FirstOrDefaultAsync(x => x.Suffix == ext && x.TypeFlag == true);
            if (ddtp == null)
            {
                results.Add(new { fileName = fullPath, success = false, error = $"该类型文件（{ext}）不能创建零部件" });
                continue;
            }

            // 查找对应的文档对象（PDDFL）
            var pdfl = await _ctx.PDDFL.FirstOrDefaultAsync(x => x.FileName == fileName);
            if (pdfl == null)
            {
                results.Add(new { fileName = fullPath, success = false, error = "请先创建文档对象" });
                continue;
            }
            // 获取文档最新版本
            var pdve = await _ctx.PDDVE.Where(v => v.PDDFLId == pdfl.Id)
                .OrderByDescending(v => v.Id).FirstOrDefaultAsync();
            var docVersion = pdve?.Version ?? "A1.0";

            // ④ 通过 PDPTD 关联关系查询该文件是否已创建了相关零件
            var existingLink = await _ctx.PDPTD.AnyAsync(x => x.PDDFLId == pdfl.Id);
            if (existingLink)
            {
                results.Add(new { fileName, success = false, error = "该文件已创建了关联零件" });
                continue;
            }

            var partName = Path.GetFileNameWithoutExtension(fileName);
            // 检查 PDMAT 同名
            var nameExists = await _ctx.PDMAT.AnyAsync(x => x.IName == partName);
            if (nameExists)
            {
                results.Add(new { fileName, success = false, error = "已存在同名零部件" });
                continue;
            }

            // ① 插入 PDMAT 零部件主表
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

            // ② 插入 PDMVE 零部件版本表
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

            // 反写主表 LastVersion
            dmatp.LastVersion = dmatpVe.Version;
            await _ctx.SaveChangesAsync();

            // ③ 创建 PDPTD 关联记录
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

    // 上传文件到工作目录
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

    // 上传文件夹（保留目录结构）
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
            var relPath = file.FileName; // webkitRelativePath 通过 FileName 传递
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

    // 扫描工作目录文件和文件夹（支持子目录）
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
            if (fi.Name.StartsWith("~$")) continue; // 跳过 Office 临时文件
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

    // 重命名文件/文件夹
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

    // 删除文件/文件夹（GET 兼容，前端 http.request("delete") 参数传递不可靠）
    [HttpGet("{id}/files/delete")]
    public async Task<ApiResponse<object>> DeleteFileGet(int id, [FromQuery] string path, [FromQuery] bool isDir = false)
    {
        return await DeleteFileInternal(id, path, isDir);
    }

    // 删除文件/文件夹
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
                // 清除子文件只读属性后递归删除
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

    // 直接打开文件（服务端 ShellExecute，类似资源管理器右键→打开）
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

    private static string ToCamel(string? s) =>
        string.IsNullOrEmpty(s) ? "" : JsonNamingPolicy.CamelCase.ConvertName(s);
}
