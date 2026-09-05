using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PDBOMController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDBOMController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page=1,[FromQuery] int pageSize=20,
        [FromQuery] string? objectId=null,[FromQuery] string? objectClass=null,
        [FromQuery] string? objectVersion=null)
    {
        var q = _ctx.PDBOM.AsQueryable();
        if(!string.IsNullOrEmpty(objectId)) q = q.Where(x => x.ObjectId == objectId);
        if(!string.IsNullOrEmpty(objectClass)) q = q.Where(x => x.ObjectClass == objectClass);
        if(!string.IsNullOrEmpty(objectVersion)) q = q.Where(x => x.ObjectVersion == objectVersion);
        var total = await q.CountAsync();
        var items = await q.OrderBy(x => x.Id)
            .Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }

    [HttpGet("tree")]
    public async Task<ApiResponse<object>> GetTree(
        [FromQuery] string objectId,[FromQuery] string objectClass,
        [FromQuery] string? objectVersion=null)
    {
        var q = _ctx.PDBOM
            .Where(x => x.ObjectId == objectId && x.ObjectClass == objectClass
                && (x.PId == null || x.PId == 0));
        if(!string.IsNullOrEmpty(objectVersion))
            q = q.Where(x => x.ObjectVersion == objectVersion);
        var roots = await q.OrderBy(x => x.Id).ToListAsync();
        List<PDBOM> all = new(roots);
        foreach(var r in roots) await LoadChildren(r.Id, all);
        var tree = BuildTree(all);
        return ApiResponse<object>.Ok(new{ items = tree });
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PDBOM>> GetById(int id)
    {
        var e = await _ctx.PDBOM.FindAsync(id);
        return e == null ? ApiResponse<PDBOM>.Fail("Not found", 404) : ApiResponse<PDBOM>.Ok(e);
    }

    /// <summary>批量导入 BOM 结构（递归）</summary>
    [HttpPost("import-tree")]
    public async Task<ApiResponse<object>> ImportTree([FromBody] BomImportRequestDto dto)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        var count = 0;
        // 1. 插入根节点
        var root = new PDBOM
        {
            ObjectClass = dto.ObjectClass,
            ObjectId = dto.ObjectId,
            ObjectVersion = dto.ObjectVersion,
            Quantity = 1,
            Creator = userName,
            CreateDate = DateTime.Now
        };
        _ctx.PDBOM.Add(root);
        await _ctx.SaveChangesAsync();
        count++;

        // 2. 递归插入子节点
        foreach (var child in dto.Children)
            count += await ImportNodeRecursive(child, root.Id, userName);

        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { count });
    }

    private async Task<int> ImportNodeRecursive(BomImportNodeDto node, int parentId, string userName)
    {
        // 检查重复：同一父节点下，相同 ObjectId + ObjectClass + ObjectVersion
        var exists = await _ctx.PDBOM.AnyAsync(x =>
            x.PId == parentId && x.ObjectId == node.ObjectId
            && x.ObjectClass == node.ObjectClass && x.ObjectVersion == node.ObjectVersion);
        if (exists) return 0;

        var bom = new PDBOM
        {
            PId = parentId,
            ObjectClass = node.ObjectClass,
            ObjectId = node.ObjectId,
            ObjectVersion = node.ObjectVersion,
            Quantity = node.Quantity,
            RelativePath = node.RelativePath,
            Creator = userName,
            CreateDate = DateTime.Now
        };
        _ctx.PDBOM.Add(bom);
        await _ctx.SaveChangesAsync();

        var count = 1;
        foreach (var child in node.Children)
            count += await ImportNodeRecursive(child, bom.Id, userName);
        return count;
    }

    [HttpPost]
    public async Task<ApiResponse<PDBOM>> Create([FromBody] PDBOM dto)
    {
        dto.Creator = User.FindFirst("Account")?.Value ?? "";
        dto.CreateDate = DateTime.Now;
        _ctx.PDBOM.Add(dto);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDBOM>.Ok(dto);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<PDBOM>> Update(int id, [FromBody] PDBOM dto)
    {
        var e = await _ctx.PDBOM.FindAsync(id);
        if(e == null) return ApiResponse<PDBOM>.Fail("Not found", 404);
        e.Quantity = dto.Quantity;
        e.ObjectVersion = dto.ObjectVersion;
        e.Remark = dto.Remark;
        e.RelativePath = dto.RelativePath;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PDBOM>.Ok(e);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var ids = new List<int>();
        await CollectIds(id, ids);
        ids.Add(id);
        var items = await _ctx.PDBOM.Where(x => ids.Contains(x.Id)).ToListAsync();
        _ctx.PDBOM.RemoveRange(items);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    private async Task LoadChildren(int pid, List<PDBOM> all)
    {
        var children = await _ctx.PDBOM.Where(x => x.PId == pid).OrderBy(x => x.Id).ToListAsync();
        foreach(var c in children) { all.Add(c); await LoadChildren(c.Id, all); }
    }

    private async Task CollectIds(int pid, List<int> ids)
    {
        var children = await _ctx.PDBOM.Where(x => x.PId == pid).Select(x => x.Id).ToListAsync();
        foreach(var cid in children) { ids.Add(cid); await CollectIds(cid, ids); }
    }

    private static List<object> BuildTree(List<PDBOM> all)
    {
        var map = all.ToDictionary(x => x.Id, x => {
            var d = new Dictionary<string, object?>{
                ["id"]=x.Id,["pId"]=x.PId,["objectId"]=x.ObjectId,
                ["objectClass"]=x.ObjectClass,["objectVersion"]=x.ObjectVersion,
                ["quantity"]=x.Quantity,["relativePath"]=x.RelativePath,
                ["remark"]=x.Remark,["createDate"]=x.CreateDate,["creator"]=x.Creator,
                ["children"]=new List<object>()
            };
            return d;
        });
        var roots = new List<object>();
        foreach(var kv in map)
        {
            var pid = all.First(x => x.Id == kv.Key).PId;
            if(pid.HasValue && map.ContainsKey(pid.Value))
                ((List<object>)map[pid.Value]["children"]!).Add(kv.Value);
            else roots.Add(kv.Value);
        }
        return roots;
    }
}
