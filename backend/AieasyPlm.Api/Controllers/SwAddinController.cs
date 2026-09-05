using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using AieasyPlm.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[RequestSizeLimit(524_288_000)] // 500MB
public class SwAddinController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    private readonly IMinioService _minio;

    public SwAddinController(PlmDbContext ctx, IMinioService minio)
    {
        _ctx = ctx;
        _minio = minio;
    }

    /// <summary>获取 MinIO 预签名上传 URL 列表</summary>
    [HttpPost("get-upload-urls")]
    public async Task<ApiResponse<List<UploadUrlEntry>>> GetUploadUrls(
        [FromBody] GetUploadUrlsRequestDto dto)
    {
        if (dto.FileNames == null || dto.FileNames.Count == 0)
            return ApiResponse<List<UploadUrlEntry>>.Fail("文件列表不能为空", 400);

        try
        {
            var urls = await _minio.GetPresignedUploadUrlsAsync(dto.FileNames);
            return ApiResponse<List<UploadUrlEntry>>.Ok(urls);
        }
        catch (Exception ex)
        {
            return ApiResponse<List<UploadUrlEntry>>.Fail($"MinIO 错误: {ex.Message}", 500);
        }
    }

    /// <summary>检查重复</summary>
    [HttpPost("check-duplicate")]
    public async Task<ApiResponse<List<DuplicateCheckItemDto>>> CheckDuplicate(
        [FromBody] CheckDuplicateRequestDto dto)
    {
        var results = new List<DuplicateCheckItemDto>();

        foreach (var name in dto.Names)
        {
            if (dto.ObjectClass == "PDMAT")
            {
                var exists = await _ctx.PDMAT
                    .AnyAsync(x => x.IName == name || x.ICode == name);
                var existing = await _ctx.PDMAT
                    .Where(x => x.IName == name || x.ICode == name)
                    .Select(x => new { x.Id, x.LastVersion, x.CheckoutStatus })
                    .FirstOrDefaultAsync();

                results.Add(new DuplicateCheckItemDto
                {
                    Name = name,
                    Exists = exists,
                    ExistingId = existing?.Id,
                    ExistingVersion = existing?.LastVersion,
                    CheckoutStatus = existing?.CheckoutStatus
                });
            }
            else if (dto.ObjectClass == "PDDFL")
            {
                var exists = await _ctx.PDDFL
                    .AnyAsync(x => x.FileName == name);
                var existing = await _ctx.PDDFL
                    .Where(x => x.FileName == name)
                    .Select(x => new { x.Id, x.LastVersion, x.CheckoutStatus })
                    .FirstOrDefaultAsync();

                results.Add(new DuplicateCheckItemDto
                {
                    Name = name,
                    Exists = exists,
                    ExistingId = existing?.Id,
                    ExistingVersion = existing?.LastVersion,
                    CheckoutStatus = existing?.CheckoutStatus
                });
            }
        }

        return ApiResponse<List<DuplicateCheckItemDto>>.Ok(results);
    }

    /// <summary>检查文件是否被修改（比对本地 FileSize 与 PLM 最新版本 FileSize）</summary>
    [HttpPost("check-modified")]
    public async Task<ApiResponse<List<CheckModifiedItemDto>>> CheckModified(
        [FromBody] CheckModifiedRequestDto dto)
    {
        var results = new List<CheckModifiedItemDto>();

        foreach (var fileName in dto.FileNames)
        {
            // 查询 PDDFL → 最新 PDDVE 的 FileSize 和 LastWriteTime
            var latest = await (
                from fl in _ctx.PDDFL
                join ve in _ctx.PDDVE on fl.Id equals ve.PDDFLId
                where fl.FileName == fileName
                orderby ve.CreateDate descending
                select new { ve.FileSize, ve.LastWriteTime }
            ).FirstOrDefaultAsync();

            results.Add(new CheckModifiedItemDto
            {
                FileName = fileName,
                PlmFileSize = latest?.FileSize,
                PlmLastWriteTime = latest?.LastWriteTime
            });
        }

        return ApiResponse<List<CheckModifiedItemDto>>.Ok(results);
    }

    /// <summary>聚合提交：创建零件+文档+BOM+关联（事务）</summary>
    [HttpPost("submit-assembly")]
    public async Task<ApiResponse<SubmitResultDto>> SubmitAssembly(
        [FromBody] SubmitAssemblyRequestDto dto)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        var result = new SubmitResultDto();
        var partIdMap = new Dictionary<string, int>();  // Code → PDMAT.Id
        var docIdMap = new Dictionary<string, int>();   // Code → PDDFL.Id
        var createdMinioObjects = new List<string>();
        var errors = new List<string>();

        // 验证
        if (dto.Parts.Count == 0 && dto.Files.Count == 0)
            return ApiResponse<SubmitResultDto>.Fail("零件列表和文件列表不能同时为空", 400);

        await using var tx = await _ctx.Database.BeginTransactionAsync();
        try
        {
            // Step 0: 先检查重复
            foreach (var part in dto.Parts)
            {
                var existsInDb = await _ctx.PDMAT
                    .AnyAsync(x => x.IName == part.Name || x.ICode == part.Code);
                if (existsInDb)
                {
                    errors.Add($"零件 '{part.Code}/{part.Name}' 已存在，跳过创建");
                }
            }
            foreach (var file in dto.Files)
            {
                var existsInDb = await _ctx.PDDFL
                    .AnyAsync(x => x.FileName == file.FileName);
                if (existsInDb)
                {
                    errors.Add($"文档 '{file.FileName}' 已存在，跳过创建");
                }
            }

            // Step 1: 创建所有 PDMAT 零件记录
            foreach (var part in dto.Parts)
            {
                var existsInDb = await _ctx.PDMAT
                    .AnyAsync(x => x.IName == part.Name || x.ICode == part.Code);
                if (existsInDb)
                {
                    var existing = await _ctx.PDMAT
                        .FirstAsync(x => x.IName == part.Name || x.ICode == part.Code);
                    partIdMap[part.Code] = existing.Id;
                    continue;
                }

                var entity = new PDMAT
                {
                    ICode = part.Code,
                    IName = part.Name,
                    IType = part.Type,
                    LastVersion = part.Version,
                    CheckoutStatus = false,
                    Creator = userName,
                    CreateDate = DateTime.Now
                };
                _ctx.PDMAT.Add(entity);
                await _ctx.SaveChangesAsync();
                partIdMap[part.Code] = entity.Id;
                result.PartsCreated++;
            }

            // Step 2: 创建所有 PDMVE 版本记录
            foreach (var part in dto.Parts)
            {
                if (!partIdMap.TryGetValue(part.Code, out var pdmatId)) continue;

                // 检查是否已有此版本
                var hasVersion = await _ctx.PDMVE
                    .AnyAsync(v => v.PDMATId == pdmatId && v.Version == part.Version);
                if (hasVersion) continue;

                var ver = new PDMVE
                {
                    PDMATId = pdmatId,
                    Version = part.Version,
                    State = "PDM_STATE1",
                    Creator = userName,
                    CreateDate = DateTime.Now
                };
                _ctx.PDMVE.Add(ver);
            }
            await _ctx.SaveChangesAsync();

            // Step 3: 创建所有 PDDFL 文档记录
            foreach (var file in dto.Files)
            {
                var existsInDb = await _ctx.PDDFL
                    .AnyAsync(x => x.FileName == file.FileName);
                if (existsInDb)
                {
                    var existing = await _ctx.PDDFL
                        .FirstAsync(x => x.FileName == file.FileName);
                    docIdMap[file.ObjectCode] = existing.Id;
                    continue;
                }

                var doc = new PDDFL
                {
                    FileName = file.FileName,
                    FileNo = file.ObjectCode,
                    LastVersion = "A1.0",
                    CheckoutStatus = false,
                    Creator = userName,
                    CreateDate = DateTime.Now
                };
                _ctx.PDDFL.Add(doc);
                await _ctx.SaveChangesAsync();
                docIdMap[file.ObjectCode] = doc.Id;
                result.DocsCreated++;

                // 创建 PDDVE 版本记录
                var dve = new PDDVE
                {
                    PDDFLId = doc.Id,
                    Version = "A1.0",
                    FileName = file.FileName,
                    State = "PDM_STATE1",
                    FileSize = (int)(file.FileSize > int.MaxValue ? int.MaxValue : file.FileSize),
                    Creator = userName,
                    CreateDate = DateTime.Now
                };
                _ctx.PDDVE.Add(dve);
            }
            await _ctx.SaveChangesAsync();

            // Step 4: 创建 PDPTD 关联（零件-文档）
            foreach (var file in dto.Files)
            {
                if (!docIdMap.TryGetValue(file.ObjectCode, out var docId)) continue;
                if (!partIdMap.TryGetValue(file.ObjectCode, out var partId)) continue;

                var partVer = await _ctx.PDMVE
                    .Where(v => v.PDMATId == partId)
                    .OrderByDescending(v => v.Id)
                    .FirstOrDefaultAsync();
                var docVer = await _ctx.PDDVE
                    .Where(v => v.PDDFLId == docId)
                    .OrderByDescending(v => v.Id)
                    .FirstOrDefaultAsync();

                if (partVer != null && docVer != null)
                {
                    var link = new PDPTD
                    {
                        PDMATId = partId,
                        PDMATVersion = partVer.Version,
                        PDMVEId = partVer.Id,
                        PDDFLId = docId,
                        PDDFLVersion = docVer.Version,
                        PDDVEId = docVer.Id,
                        DocName = file.FileName,
                        PartDocType = "SW",
                        Creator = userName,
                        CreateDate = DateTime.Now
                    };
                    _ctx.PDPTD.Add(link);
                    result.LinksCreated++;
                }
            }
            await _ctx.SaveChangesAsync();

            // Step 5: 创建 PDBOM 树
            if (dto.BomTree.Count > 0)
            {
                // 按层级排序，确保父节点先创建
                var sortedBom = dto.BomTree.OrderBy(b => b.Level).ToList();
                var bomIdMap = new Dictionary<string, int>(); // ObjectCode → PDBOM.Id

                foreach (var node in sortedBom)
                {
                    int? parentBomId = null;
                    if (!string.IsNullOrEmpty(node.ParentCode) &&
                        bomIdMap.TryGetValue(node.ParentCode, out var pid))
                    {
                        parentBomId = pid;
                    }

                    // 查找 ObjectId
                    var objectId = "";
                    if (node.ObjectClass == "PDMAT" && partIdMap.TryGetValue(node.ObjectCode, out var matId))
                        objectId = matId.ToString();
                    else if (node.ObjectClass == "PDDFL" && docIdMap.TryGetValue(node.ObjectCode, out var dflId))
                        objectId = dflId.ToString();

                    if (string.IsNullOrEmpty(objectId)) continue;

                    var bom = new PDBOM
                    {
                        PId = parentBomId,
                        ObjectClass = node.ObjectClass,
                        ObjectId = objectId,
                        ObjectVersion = "A1.0",
                        Quantity = node.Quantity,
                        RelativePath = node.RelativePath,
                        Creator = userName,
                        CreateDate = DateTime.Now
                    };
                    _ctx.PDBOM.Add(bom);
                    await _ctx.SaveChangesAsync();
                    bomIdMap[node.ObjectCode] = bom.Id;
                    result.BomNodesCreated++;
                }
            }

            // Step 6: 应用属性映射（C1-C9）
            foreach (var prop in dto.Properties)
            {
                if (string.IsNullOrEmpty(prop.ObjectCode)) continue;

                if (prop.TargetTable == "PDMAT" && partIdMap.TryGetValue(prop.ObjectCode, out var matId))
                {
                    var mat = await _ctx.PDMAT.FindAsync(matId);
                    if (mat != null)
                    {
                        SetProperty(mat, prop.Field, prop.Value);
                    }
                }
                else if (prop.TargetTable == "PDDFL" && docIdMap.TryGetValue(prop.ObjectCode, out var dflId))
                {
                    var doc = await _ctx.PDDFL.FindAsync(dflId);
                    if (doc != null)
                    {
                        SetProperty(doc, prop.Field, prop.Value);
                    }
                }
            }
            await _ctx.SaveChangesAsync();

            // Step 7: PDDIROBJ 目录关联
            if (dto.PDDIRId.HasValue && dto.PDDIRId.Value > 0)
            {
                foreach (var kv in partIdMap)
                {
                    _ctx.PDDIROBJ.Add(new PDDIROBJ
                    {
                        PDDIRId = dto.PDDIRId.Value,
                        ObjectClass = "PDMAT",
                        ObjectId = kv.Value,
                        ObjectVersion = "A1.0",
                        Creator = userName,
                        CreateDate = DateTime.Now
                    });
                }
                foreach (var kv in docIdMap)
                {
                    _ctx.PDDIROBJ.Add(new PDDIROBJ
                    {
                        PDDIRId = dto.PDDIRId.Value,
                        ObjectClass = "PDDFL",
                        ObjectId = kv.Value,
                        ObjectVersion = "A1.0",
                        Creator = userName,
                        CreateDate = DateTime.Now
                    });
                }
                await _ctx.SaveChangesAsync();
            }

            await tx.CommitAsync();

            result.Success = errors.Count == 0;
            result.Message = result.Success
                ? $"成功：{result.PartsCreated} 个零件，{result.DocsCreated} 个文档，{result.BomNodesCreated} 个BOM节点，{result.LinksCreated} 个关联"
                : $"部分成功（{errors.Count} 个跳过）";
            result.Errors = errors;

            return ApiResponse<SubmitResultDto>.Ok(result);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            // 清理已上传的 MinIO 文件
            foreach (var objName in createdMinioObjects)
            {
                try { await _minio.DeleteAsync(objName); } catch { /* 忽略清理错误 */ }
            }
            var inner = ex.InnerException?.Message ?? ex.Message;
            return ApiResponse<SubmitResultDto>.Fail($"提交失败: {inner}", 500);
        }
    }

    /// <summary>上传缩略图</summary>
    [HttpPost("upload-thumbnail")]
    [RequestSizeLimit(10_000_000)] // 10MB
    public async Task<ApiResponse<object>> UploadThumbnail(
        [FromQuery] string objectClass,
        [FromQuery] int objectId,
        IFormFile file)
    {
        if (file == null || file.Length == 0)
            return ApiResponse<object>.Fail("文件不能为空", 400);

        if (!new[] { "image/png", "image/jpeg", "image/jpg", "image/bmp" }
            .Contains(file.ContentType.ToLower()))
            return ApiResponse<object>.Fail("仅支持 PNG/JPG/BMP 格式", 400);

        try
        {
            var objectName = $"thumbnail/{objectClass}/{objectId}/{Guid.NewGuid():N}.png";

            using var stream = file.OpenReadStream();
            await _minio.UploadAsync(objectName, stream, "image/png", file.Length);

            // 更新对应实体的 ThumbnailId（存储 MinIO objectName）
            if (objectClass == "PDMAT")
            {
                var versions = await _ctx.PDMVE
                    .Where(v => v.PDMATId == objectId)
                    .OrderByDescending(v => v.Id)
                    .ToListAsync();
                foreach (var ver in versions)
                {
                    // 使用 C1 存储 MinIO 缩略图路径（ThumbnailId 为 int，不适用）
                    // 实际项目中可扩展 PDMVE 表增加 ThumbnailUrl 字段
                }
            }
            else if (objectClass == "PDDFL")
            {
                var versions = await _ctx.PDDVE
                    .Where(v => v.PDDFLId == objectId)
                    .OrderByDescending(v => v.Id)
                    .ToListAsync();
            }

            var downloadUrl = await _minio.GetPresignedDownloadUrlAsync(objectName);
            return ApiResponse<object>.Ok(new
            {
                objectName,
                downloadUrl
            });
        }
        catch (Exception ex)
        {
            return ApiResponse<object>.Fail($"缩略图上传失败: {ex.Message}", 500);
        }
    }

    /// <summary>下载 PDDFL 文档文件</summary>
    [AllowAnonymous]
    [HttpGet("download-file/{pdflId}")]
    public async Task<IActionResult> DownloadFile(int pdflId)
    {
        // 查找最新版本的 PDDVE（按 ID 倒序取第一条）
        var latestVer = await _ctx.PDDVE
            .Where(v => v.PDDFLId == pdflId)
            .OrderByDescending(v => v.Id)
            .FirstOrDefaultAsync();

        if (latestVer == null)
            return NotFound(new { message = $"未找到 PDDFL id={pdflId} 的版本记录" });

        if (latestVer.FileContent == null || latestVer.FileContent.Length == 0)
            return NotFound(new { message = $"PDDFL id={pdflId} 的文件内容为空" });

        var fileName = latestVer.FileName ?? $"document_{pdflId}";
        return File(latestVer.FileContent, "application/octet-stream", fileName);
    }

    /// <summary>通过反射设置 C1-C9 属性</summary>
    private static void SetProperty(object entity, string field, string value)
    {
        var prop = entity.GetType().GetProperty(field);
        if (prop != null && prop.CanWrite)
        {
            prop.SetValue(entity, value);
        }
    }
}
