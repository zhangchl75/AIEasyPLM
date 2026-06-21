using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

/// <summary>通用检入/检出/撤销检出操作</summary>
[ApiController][Route("api/[controller]")][Authorize]
public class PDMOperationController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDMOperationController(PlmDbContext ctx) => _ctx = ctx;

    /// <summary>DTO: 操作请求</summary>
    public class OperationRequest
    {
        public List<int> DDFLIDS { get; set; } = new();
        public List<int> DMATPIDS { get; set; } = new();
        public string? OperationDesc { get; set; }
    }

    // ==================== 检入 ====================
    [HttpPost("check-in")]
    public async Task<ApiResponse<object>> CheckIn([FromBody] OperationRequest req)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        var logId = await WriteLog(userName, "CHECKIN", req.OperationDesc, "");

        foreach (var id in req.DDFLIDS)
        {
            var doc = await _ctx.PDDFL.FindAsync(id);
            if (doc == null) continue;

            // 版本号：带D则去D升版(A1.0D→A1.1)，不带D维持原版本
            var currentVer = doc.LastVersion ?? "A1.0";
            var newVer = currentVer.EndsWith("D")
                ? IncrementVersion(currentVer.TrimEnd('D'))
                : currentVer;

            // 更新 PDDFL
            doc.CheckoutStatus = false;
            doc.LastVersion = newVer;
            doc.Updator = userName;
            doc.UpdateDate = DateTime.Now;

            // 更新最新 PDDVE 版本号（去D）
            var dVersion = await _ctx.PDDVE
                .Where(v => v.PDDFLId == id && v.Version != null && v.Version.EndsWith("D"))
                .OrderByDescending(v => v.Version)
                .FirstOrDefaultAsync();
            if (dVersion != null)
            {
                dVersion.Version = newVer;
                dVersion.State = "PDM_STATE1";
                dVersion.Creator = userName;
                dVersion.CreateDate = DateTime.Now;
            }

            // 更新 PDBOM 中引用该文档D版本的记录
            var bomItems = await _ctx.PDBOM.Where(b => b.ObjectClass == "PDDFL" && b.ObjectId == id.ToString() && b.ObjectVersion == currentVer).ToListAsync();
            foreach (var b in bomItems) b.ObjectVersion = newVer;

            // 更新 PDPTD 中引用该文档的记录（文档检入：只修改文档版本）
            var ptItems = await _ctx.PDPTD.Where(p => p.PDDFLId == id && p.PDDFLVersion == currentVer).ToListAsync();
            foreach (var p in ptItems) p.PDDFLVersion = newVer;

            // 更新 PDDIROBJ 版本号（去D升版）
            var objItems = await _ctx.PDDIROBJ.Where(o => o.ObjectClass == "PDDFL" && o.ObjectId == id && o.ObjectVersion == currentVer).ToListAsync();
            foreach (var o in objItems) o.ObjectVersion = newVer;

            // 附件版本升级：带D则去D升版
            await UpgradeAttachments("PDDFL", id, currentVer, newVer);

            await _ctx.PLOGOBJ.AddAsync(new PLOGOBJ { LogId = logId, ObjectId = id, ObjectClass = "PDDFL", Remark = $"检入 {currentVer}→{newVer}" });
        }

        foreach (var id in req.DMATPIDS)
        {
            var part = await _ctx.PDMAT.FindAsync(id);
            if (part == null) continue;

            var currentVer = part.LastVersion ?? "A1.0";
            var newVer = currentVer.EndsWith("D")
                ? IncrementVersion(currentVer.TrimEnd('D'))
                : currentVer;

            part.CheckoutStatus = false;
            part.LastVersion = newVer;
            part.Updator = userName;
            part.UpdateDate = DateTime.Now;

            var dVersion = await _ctx.PDMVE
                .Where(v => v.PDMATId == id && v.Version != null && v.Version.EndsWith("D"))
                .OrderByDescending(v => v.Version)
                .FirstOrDefaultAsync();
            if (dVersion != null)
            {
                dVersion.Version = newVer;
                dVersion.State = "PDM_STATE1";
                dVersion.Creator = userName;
                dVersion.CreateDate = DateTime.Now;
            }

            var bomItems = await _ctx.PDBOM.Where(b => b.ObjectClass == "PDMAT" && b.ObjectId == id.ToString() && b.ObjectVersion == currentVer).ToListAsync();
            foreach (var b in bomItems) b.ObjectVersion = newVer;

            var ptItems = await _ctx.PDPTD.Where(p => p.PDMATId == id && p.PDMATVersion == currentVer).ToListAsync();
            foreach (var p in ptItems) p.PDMATVersion = newVer;

            var objItems = await _ctx.PDDIROBJ.Where(o => o.ObjectClass == "PDMAT" && o.ObjectId == id && o.ObjectVersion == currentVer).ToListAsync();
            foreach (var o in objItems) o.ObjectVersion = newVer;

            // 附件版本升级：带D则去D升版
            await UpgradeAttachments("PDMAT", id, currentVer, newVer);

            await _ctx.PLOGOBJ.AddAsync(new PLOGOBJ { LogId = logId, ObjectId = id, ObjectClass = "PDMAT", Remark = $"检入 {currentVer}→{newVer}" });
        }

        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { logId });
    }

    // ==================== 检出 ====================
    [HttpPost("check-out")]
    public async Task<ApiResponse<object>> CheckOut([FromBody] OperationRequest req)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";

        // 检出文档时，连带检出关联的未检出零部件（标记为自动包含）
        var autoPartIds = new HashSet<int>();
        if (req.DDFLIDS.Count > 0)
        {
            var relatedPartIds = await _ctx.PDPTD
                .Where(p => req.DDFLIDS.Contains(p.PDDFLId ?? 0))
                .Select(p => p.PDMATId ?? 0)
                .Where(id => id > 0 && !req.DMATPIDS.Contains(id))
                .Distinct()
                .ToListAsync();
            foreach (var pid in relatedPartIds)
            {
                var part = await _ctx.PDMAT.FindAsync(pid);
                if (part != null && !(part.CheckoutStatus ?? true))
                {
                    req.DMATPIDS.Add(pid);
                    autoPartIds.Add(pid);
                }
            }
        }

        var logId = await WriteLog(userName, "CHECKOUT", req.OperationDesc, "");
        // 保存每个对象的 oldVer → dVer 映射，供阶段二使用
        var docVersions = new Dictionary<int, (string oldVer, string dVer)>();
        var partVersions = new Dictionary<int, (string oldVer, string dVer)>();

        // ===== 阶段一：完成所有对象检出（更新 LastVersion、创建 D 版本、复制 BOM） =====
        foreach (var id in req.DDFLIDS)
        {
            var doc = await _ctx.PDDFL.FindAsync(id);
            if (doc == null || (doc.CheckoutStatus ?? false) == true) continue;

            var currentVer = doc.LastVersion ?? "A1.0";
            var dVer = currentVer + "D";
            docVersions[id] = (currentVer, dVer);

            var latestVer = await _ctx.PDDVE.Where(v => v.PDDFLId == id && v.Version == currentVer).FirstOrDefaultAsync();
            if (latestVer != null)
            {
                _ctx.PDDVE.Add(new PDDVE
                {
                    PDDFLId = id, Version = dVer, FileName = latestVer.FileName,
                    State = "PDM_STATE1", FileContent = latestVer.FileContent,
                    FileSize = latestVer.FileSize, Creator = userName, CreateDate = DateTime.Now,
                    Remark = latestVer.Remark, ThumbnailId = latestVer.ThumbnailId
                });
            }

            doc.CheckoutStatus = true;
            doc.LastVersion = dVer;
            doc.Updator = userName;
            doc.UpdateDate = DateTime.Now;

            await CopyBomTree(id.ToString(), "PDDFL", currentVer, dVer, userName);

            // 复制附件到 D 版本
            await CopyAttachments("PDDFL", id, currentVer, dVer, userName);

            var objItems = await _ctx.PDDIROBJ.Where(o => o.ObjectClass == "PDDFL" && o.ObjectId == id && o.ObjectVersion == currentVer).ToListAsync();
            foreach (var o in objItems) o.ObjectVersion = dVer;

            await _ctx.PLOGOBJ.AddAsync(new PLOGOBJ { LogId = logId, ObjectId = id, ObjectClass = "PDDFL", Remark = $"检出 {currentVer}→{dVer}" });
        }

        foreach (var id in req.DMATPIDS)
        {
            var part = await _ctx.PDMAT.FindAsync(id);
            if (part == null || (part.CheckoutStatus ?? false) == true) continue;

            var currentVer = part.LastVersion ?? "A1.0";
            var dVer = currentVer + "D";
            partVersions[id] = (currentVer, dVer);

            var latestVer = await _ctx.PDMVE.Where(v => v.PDMATId == id && v.Version == currentVer).FirstOrDefaultAsync();
            if (latestVer != null)
            {
                _ctx.PDMVE.Add(new PDMVE
                {
                    PDMATId = id, Version = dVer, State = "PDM_STATE1",
                    Creator = userName, CreateDate = DateTime.Now,
                    Remark = latestVer.Remark, ThumbnailId = latestVer.ThumbnailId
                });
            }

            part.CheckoutStatus = true;
            part.LastVersion = dVer;
            part.Updator = userName;
            part.UpdateDate = DateTime.Now;

            await CopyBomTree(id.ToString(), "PDMAT", currentVer, dVer, userName);

            // 复制附件到 D 版本
            await CopyAttachments("PDMAT", id, currentVer, dVer, userName);

            var objItems = await _ctx.PDDIROBJ.Where(o => o.ObjectClass == "PDMAT" && o.ObjectId == id && o.ObjectVersion == currentVer).ToListAsync();
            foreach (var o in objItems) o.ObjectVersion = dVer;

            await _ctx.PLOGOBJ.AddAsync(new PLOGOBJ { LogId = logId, ObjectId = id, ObjectClass = "PDMAT", Remark = $"检出 {currentVer}→{dVer}" });
        }

        // 先保存一次，确保所有对象的 LastVersion 已更新
        await _ctx.SaveChangesAsync();

        // ===== 阶段二：所有对象检出完成后，复制 PDPTD 关联关系（此时可取到最新版本） =====
        foreach (var kv in docVersions)
        {
            var id = kv.Key;
            var (oldVer, dVer) = kv.Value;
            var ptItems = await _ctx.PDPTD.Where(p => p.PDDFLId == id && p.PDDFLVersion == oldVer).ToListAsync();
            foreach (var p in ptItems)
            {
                var matVer = p.PDMATVersion;
                if (p.PDMATId.HasValue)
                {
                    var linkedPart = await _ctx.PDMAT.FindAsync(p.PDMATId.Value);
                    if (linkedPart != null) matVer = linkedPart.LastVersion ?? p.PDMATVersion;
                }
                _ctx.PDPTD.Add(new PDPTD
                {
                    PDMVEId = p.PDMVEId, PDDVEId = p.PDDVEId, PDMATId = p.PDMATId,
                    PDMATVersion = matVer, PDDFLId = p.PDDFLId, PDDFLVersion = dVer,
                    PartDocType = p.PartDocType, DocName = p.DocName,
                    CreateDate = DateTime.Now, Creator = userName,
                    IsShowDetail = p.IsShowDetail, Remark = p.Remark
                });
            }
        }

        foreach (var kv in partVersions)
        {
            var id = kv.Key;
            if (autoPartIds.Contains(id)) continue; // 文档检出时已处理
            var (oldVer, dVer) = kv.Value;
            var ptItems = await _ctx.PDPTD.Where(p => p.PDMATId == id && p.PDMATVersion == oldVer).ToListAsync();
            foreach (var p in ptItems)
            {
                var flVer = p.PDDFLVersion;
                if (p.PDDFLId.HasValue)
                {
                    var linkedDoc = await _ctx.PDDFL.FindAsync(p.PDDFLId.Value);
                    if (linkedDoc != null) flVer = linkedDoc.LastVersion ?? p.PDDFLVersion;
                }
                _ctx.PDPTD.Add(new PDPTD
                {
                    PDMVEId = p.PDMVEId, PDDVEId = p.PDDVEId, PDMATId = p.PDMATId,
                    PDMATVersion = dVer, PDDFLId = p.PDDFLId, PDDFLVersion = flVer,
                    PartDocType = p.PartDocType, DocName = p.DocName,
                    CreateDate = DateTime.Now, Creator = userName,
                    IsShowDetail = p.IsShowDetail, Remark = p.Remark
                });
            }
        }

        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { logId, relatedParts = req.DMATPIDS });
    }

    // ==================== 撤销检出 ====================
    [HttpPost("cancel-check-out")]
    public async Task<ApiResponse<object>> CancelCheckOut([FromBody] OperationRequest req)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        var logId = await WriteLog(userName, "CANCELCHECKOUT", req.OperationDesc, "");

        foreach (var id in req.DDFLIDS)
        {
            var doc = await _ctx.PDDFL.FindAsync(id);
            if (doc == null) continue;

            var currentVer = doc.LastVersion ?? "";
            if (!currentVer.EndsWith("D")) continue;

            var originalVer = currentVer.TrimEnd('D');

            // 删除 D 版本
            var dVersions = await _ctx.PDDVE.Where(v => v.PDDFLId == id && v.Version == currentVer).ToListAsync();
            _ctx.PDDVE.RemoveRange(dVersions);

            // 还原 PDDFL
            doc.CheckoutStatus = false;
            doc.LastVersion = originalVer;
            doc.Updator = userName;
            doc.UpdateDate = DateTime.Now;

            // 删除 PDBOM D 版本记录
            var bomDItems = await _ctx.PDBOM.Where(b => b.ObjectClass == "PDDFL" && b.ObjectId == id.ToString() && b.ObjectVersion == currentVer).ToListAsync();
            _ctx.PDBOM.RemoveRange(bomDItems);

            // 删除 PDPTD D 版本记录
            // 删除 D 版本 PDPTD 记录
            var ptDItems = await _ctx.PDPTD.Where(p => p.PDDFLId == id && p.PDDFLVersion == currentVer).ToListAsync();
            _ctx.PDPTD.RemoveRange(ptDItems);

            // 还原 PDDIROBJ ObjectVersion
            var objItems = await _ctx.PDDIROBJ.Where(o => o.ObjectClass == "PDDFL" && o.ObjectId == id && o.ObjectVersion == currentVer).ToListAsync();
            foreach (var o in objItems) o.ObjectVersion = originalVer;

            await _ctx.PLOGOBJ.AddAsync(new PLOGOBJ { LogId = logId, ObjectId = id, ObjectClass = "PDDFL", Remark = $"撤销检出 {currentVer}→{originalVer}" });
        }

        foreach (var id in req.DMATPIDS)
        {
            var part = await _ctx.PDMAT.FindAsync(id);
            if (part == null) continue;

            var currentVer = part.LastVersion ?? "";
            if (!currentVer.EndsWith("D")) continue;

            var originalVer = currentVer.TrimEnd('D');

            var dVersions = await _ctx.PDMVE.Where(v => v.PDMATId == id && v.Version == currentVer).ToListAsync();
            _ctx.PDMVE.RemoveRange(dVersions);

            part.CheckoutStatus = false;
            part.LastVersion = originalVer;
            part.Updator = userName;
            part.UpdateDate = DateTime.Now;

            var bomDItems = await _ctx.PDBOM.Where(b => b.ObjectClass == "PDMAT" && b.ObjectId == id.ToString() && b.ObjectVersion == currentVer).ToListAsync();
            _ctx.PDBOM.RemoveRange(bomDItems);

            // 删除 D 版本 PDPTD 记录
            var ptDItems = await _ctx.PDPTD.Where(p => p.PDMATId == id && p.PDMATVersion == currentVer).ToListAsync();
            _ctx.PDPTD.RemoveRange(ptDItems);

            var objItems = await _ctx.PDDIROBJ.Where(o => o.ObjectClass == "PDMAT" && o.ObjectId == id && o.ObjectVersion == currentVer).ToListAsync();
            foreach (var o in objItems) o.ObjectVersion = originalVer;

            await _ctx.PLOGOBJ.AddAsync(new PLOGOBJ { LogId = logId, ObjectId = id, ObjectClass = "PDMAT", Remark = $"撤销检出 {currentVer}→{originalVer}" });
        }

        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { logId });
    }

    // ==================== 辅助方法 ====================
    private async Task<int> WriteLog(string account, string opType, string? desc, string? objectClass)
    {
        var log = new PLOG
        {
            Account = account,
            OperationTime = DateTime.Now,
            OperationType = opType,
            OperationDesc = desc,
            ObjectClass = objectClass
        };
        _ctx.PLOG.Add(log);
        await _ctx.SaveChangesAsync();
        return log.Id;
    }

    /// <summary>递归复制 BOM 产品结构树（含所有子节点），保持 id/pid 父子关系</summary>
    private async Task CopyBomTree(string rootObjectId, string objectClass, string rootOldVer, string rootNewVer, string userName)
    {
        // 第一步：找到根节点，递归收集整棵树
        var roots = await _ctx.PDBOM
            .Where(b => b.ObjectClass == objectClass && b.ObjectId == rootObjectId
                && b.ObjectVersion == rootOldVer && (b.PId == null || b.PId == 0))
            .OrderBy(b => b.Id)
            .ToListAsync();
        var allOld = new List<PDBOM>();
        foreach (var root in roots)
        {
            allOld.Add(root); // 根节点本身也要复制
            await CollectBomTree(root.Id, allOld);
        }
        if (allOld.Count == 0) return;

        // 第二步：创建副本（根节点用新版本，子节点保留原 ObjectVersion）
        var oldToNew = new Dictionary<int, int>();
        foreach (var b in allOld)
        {
            var copyVer = (b.ObjectId == rootObjectId && b.ObjectVersion == rootOldVer) ? rootNewVer : b.ObjectVersion;
            _ctx.PDBOM.Add(new PDBOM
            {
                PId = null, ObjectClass = b.ObjectClass, ObjectId = b.ObjectId,
                ObjectVersion = copyVer, Quantity = b.Quantity, RelativePath = b.RelativePath,
                Creator = userName, CreateDate = DateTime.Now, Remark = b.Remark
            });
            oldToNew[b.Id] = 0;
        }
        await _ctx.SaveChangesAsync();

        // 第三步：按插入顺序匹配新 ID
        var newList = await _ctx.PDBOM
            .OrderByDescending(b => b.Id).Take(allOld.Count).OrderBy(b => b.Id).ToListAsync();
        for (int i = 0; i < allOld.Count && i < newList.Count; i++)
            oldToNew[allOld[i].Id] = newList[i].Id;

        // 第四步：修正 PId 引用
        foreach (var b in allOld)
        {
            if (b.PId.HasValue && oldToNew.TryGetValue(b.PId.Value, out var newPId) && newPId > 0)
            {
                if (oldToNew.TryGetValue(b.Id, out var newId) && newId > 0)
                {
                    var copy = newList.FirstOrDefault(x => x.Id == newId);
                    if (copy != null) copy.PId = newPId;
                }
            }
        }
    }

    /// <summary>复制附件到 D 版本</summary>
    private async Task CopyAttachments(string objectClass, int objectId, string oldVer, string newVer, string userName)
    {
        var items = await _ctx.PDMATH
            .Where(a => a.AthClass == objectClass && a.ObjectId == objectId && a.ObjectClass == oldVer)
            .ToListAsync();
        foreach (var a in items)
        {
            _ctx.PDMATH.Add(new PDMATH
            {
                AthClass = a.AthClass,
                ObjectId = a.ObjectId,
                ObjectClass = newVer,
                FileName = a.FileName,
                FileContent = a.FileContent,
                AthDesc = a.AthDesc,
                Creator = userName,
                CreateDate = DateTime.Now.ToString("yyyy-MM-dd"),
                Remark = a.Remark
            });
        }
    }

    /// <summary>附件版本升级：ObjectClass 从 oldVer 改为 newVer（去D升版）</summary>
    private async Task UpgradeAttachments(string objectClass, int objectId, string oldVer, string newVer)
    {
        var items = await _ctx.PDMATH
            .Where(a => a.AthClass == objectClass && a.ObjectId == objectId && a.ObjectClass == oldVer)
            .ToListAsync();
        foreach (var a in items) a.ObjectClass = newVer;
    }

    /// <summary>递归收集 BOM 树（父 + 所有子孙）</summary>
    private async Task CollectBomTree(int parentId, List<PDBOM> all)
    {
        var children = await _ctx.PDBOM.Where(b => b.PId == parentId).OrderBy(b => b.Id).ToListAsync();
        foreach (var c in children)
        {
            all.Add(c);
            await CollectBomTree(c.Id, all);
        }
    }

    /// <summary>版本号递增：A1.0→A1.1, A1.9→A1.10, A2.0→A2.1</summary>
    private static string IncrementVersion(string ver)
    {
        var lastDot = ver.LastIndexOf('.');
        if (lastDot < 0) return ver + ".1";
        var prefix = ver.Substring(0, lastDot + 1);
        if (int.TryParse(ver.Substring(lastDot + 1), out var num))
            return prefix + (num + 1);
        return ver + ".1";
    }
}
