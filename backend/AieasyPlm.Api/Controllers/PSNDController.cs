using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PSNDController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PSNDController(PlmDbContext ctx) => _ctx = ctx;

    // ====== PSND CRUD ======

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? keyword = null)
    {
        var q = _ctx.PSND.AsQueryable();
        if (!string.IsNullOrEmpty(keyword))
            q = q.Where(x =>
                (x.SendCode != null && x.SendCode.Contains(keyword)) ||
                (x.SendName != null && x.SendName.Contains(keyword)) ||
                (x.SendDesc != null && x.SendDesc.Contains(keyword)) ||
                (x.Sender != null && x.Sender.Contains(keyword)) ||
                (x.Receiver != null && x.Receiver.Contains(keyword)));
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.CreateDate)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new { items, total, page, pageSize });
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PSND>> Get(int id)
    {
        var e = await _ctx.PSND.FindAsync(id);
        return e == null ? ApiResponse<PSND>.Fail("Not found", 404) : ApiResponse<PSND>.Ok(e);
    }

    [HttpPost]
    public async Task<ApiResponse<PSND>> Create([FromBody] PSND e)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        e.Creator = userName;
        e.CreateDate = DateTime.Now;
        if (string.IsNullOrEmpty(e.SendCode))
            e.SendCode = "SN" + DateTime.Now.ToString("yyyyMMddHHmmss");
        e.State ??= "PDM_STATE1";
        e.Sender ??= userName;

        _ctx.PSND.Add(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PSND>.Ok(e);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<PSND>> Update(int id, [FromBody] PSND e)
    {
        var x = await _ctx.PSND.FindAsync(id);
        if (x == null) return ApiResponse<PSND>.Fail("Not found", 404);
        var oc = x.Creator; var od = x.CreateDate; var oc2 = x.SendCode;
        _ctx.Entry(x).CurrentValues.SetValues(e);
        x.Id = id; x.Creator = oc; x.CreateDate = od; x.SendCode = oc2;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PSND>.Ok(x);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var x = await _ctx.PSND.FindAsync(id);
        if (x == null) return ApiResponse<bool>.Fail("发放单不存在", 404);
        if (!string.IsNullOrEmpty(x.FlowCode)) return ApiResponse<bool>.Fail("已执行审批流程，不能删除");
        if (x.State != "PDM_STATE1") return ApiResponse<bool>.Fail("当前状态不允许删除");

        var objs = await _ctx.PSNDOBJ.Where(o => o.PSNDId == id).ToListAsync();
        _ctx.PSNDOBJ.RemoveRange(objs);
        var aths = await _ctx.PDMATH.Where(a => a.AthClass == "PSND" && a.ObjectId == id).ToListAsync();
        _ctx.PDMATH.RemoveRange(aths);
        _ctx.PSND.Remove(x);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    // ====== 表配置 ======

    [AllowAnonymous][HttpGet("table-config")]
    public async Task<ApiResponse<object>> GetTableConfig()
    {
        await ImportColumnsFromSchema("PSND");
        var cols = await _ctx.ACLN
            .Where(a => a.tablename == "PSND")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID, a.columnname, a.chname, a.isvisable, a.displayindex, a.colwidth, a.isfix, a.isreadonly, a.IsNotNull, a.IsNeed, a.DefaultValue })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { columns = cols });
    }

    private async Task ImportColumnsFromSchema(string tableName)
    {
        try
        {
            if (await _ctx.ACLN.AnyAsync(a => a.tablename == tableName)) return;
            var sql = $"SELECT c.column_name AS \"COLUMN_NAME\", col_description((c.table_schema||'.'||c.table_name)::regclass, c.ordinal_position) AS \"COLUMN_COMMENT\" FROM information_schema.columns c WHERE c.table_schema='public' AND c.table_name=LOWER('{tableName}') ORDER BY c.ordinal_position";
            var cols = await _ctx.Database.SqlQueryRaw<ColumnSchema>(sql).ToListAsync();
            int idx = 1;
            foreach (var c in cols)
            {
                _ctx.ACLN.Add(new ACLN
                {
                    ID = $"{tableName} {c.COLUMN_NAME}", tablename = tableName, columnname = c.COLUMN_NAME,
                    chname = string.IsNullOrEmpty(c.COLUMN_COMMENT) ? c.COLUMN_NAME : c.COLUMN_COMMENT,
                    isvisable = c.COLUMN_NAME != "ObjectCode" && c.COLUMN_NAME != "ProductionCode" && c.COLUMN_NAME != "TaskCode",
                    displayindex = idx,
                    colwidth = c.COLUMN_NAME.Contains("Desc") || c.COLUMN_NAME.Contains("Name") ? 160 : 100,
                    isreadonly = c.COLUMN_NAME == "Id" || c.COLUMN_NAME == "Creator" || c.COLUMN_NAME == "CreateDate",
                    IsNotNull = c.COLUMN_NAME == "SendCode" || c.COLUMN_NAME == "SendName"
                });
                idx++;
            }
            await _ctx.SaveChangesAsync();
        }
        catch { }
    }

    // ====== PSNDOBJ 关联对象 ======

    [AllowAnonymous][HttpGet("{id}/objects")]
    public async Task<ApiResponse<object>> GetObjects(int id)
    {
        var objs = await _ctx.PSNDOBJ.Where(o => o.PSNDId == id).OrderBy(o => o.Id).ToListAsync();
        if (objs.Count == 0) return ApiResponse<object>.Ok(new { items = Array.Empty<object>() });

        var docIds = objs.Where(o => o.ObjectClass == "PDDFL" && int.TryParse(o.ObjectId, out _))
            .Select(o => int.Parse(o.ObjectId!)).Distinct().ToList();
        var docs = docIds.Count > 0
            ? await _ctx.PDDFL.Where(d => docIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id)
            : new Dictionary<int, PDDFL>();

        var result = objs.Select(obj =>
        {
            string? objectCode = null, objectName = null, objectType = null;
            if (obj.ObjectClass == "PDDFL" && int.TryParse(obj.ObjectId, out var did) && docs.ContainsKey(did))
            { var d = docs[did]; objectCode = d.FileNo; objectName = d.FileName; objectType = d.FileClassCode; }
            return new { obj.Id, obj.PSNDId, obj.ObjectClass, obj.ObjectId, obj.ObjectVer, obj.ObjectDirId, obj.Creator, obj.CreateDate, obj.Remark, ObjectCode = objectCode, ObjectName = objectName, ObjectType = objectType };
        }).ToList();
        return ApiResponse<object>.Ok(new { items = result });
    }

    [HttpPost("{id}/objects")]
    public async Task<ApiResponse<PSNDOBJ>> AddObject(int id, [FromBody] PSNDOBJ obj)
    {
        var exists = await _ctx.PSNDOBJ.AnyAsync(o => o.PSNDId == id && o.ObjectClass == obj.ObjectClass && o.ObjectId == obj.ObjectId);
        if (exists) return ApiResponse<PSNDOBJ>.Fail("该对象已关联");
        var userName = User.FindFirst("Account")?.Value ?? "";
        obj.PSNDId = id; obj.Creator = userName; obj.CreateDate = DateTime.Now;
        _ctx.PSNDOBJ.Add(obj);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PSNDOBJ>.Ok(obj);
    }

    [HttpDelete("{id}/objects/{objId}")]
    public async Task<ApiResponse<bool>> RemoveObject(int id, int objId)
    {
        var obj = await _ctx.PSNDOBJ.FirstOrDefaultAsync(o => o.Id == objId && o.PSNDId == id);
        if (obj == null) return ApiResponse<bool>.Fail("关联对象不存在", 404);
        _ctx.PSNDOBJ.Remove(obj);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    [HttpPost("{id}/collect-objects")]
    public async Task<ApiResponse<object>> CollectObjects(int id, [FromBody] List<CollectObjDto> objects)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        var existing = await _ctx.PSNDOBJ.Where(o => o.PSNDId == id).Select(o => $"{o.ObjectClass}|{o.ObjectId}").ToListAsync();
        var set = new HashSet<string>(existing);
        int added = 0;
        foreach (var obj in objects)
        {
            if (set.Contains($"{obj.ObjectClass}|{obj.ObjectId}")) continue;
            set.Add($"{obj.ObjectClass}|{obj.ObjectId}");
            _ctx.PSNDOBJ.Add(new PSNDOBJ { PSNDId = id, ObjectClass = obj.ObjectClass, ObjectId = obj.ObjectId, ObjectVer = obj.ObjectVersion ?? "A1.0", Creator = userName, CreateDate = DateTime.Now });
            added++;
        }
        if (added > 0) await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { added });
    }

    // ====== 审批流 ======

    [AllowAnonymous][HttpGet("{id}/flow")]
    public async Task<ApiResponse<object>> GetFlow(int id)
    {
        var psnd = await _ctx.PSND.FindAsync(id);
        if (psnd == null || string.IsNullOrEmpty(psnd.FlowCode)) return ApiResponse<object>.Ok(new { flow = (object?)null, nodes = Array.Empty<object>() });
        if (!int.TryParse(psnd.FlowCode, out var flowId)) return ApiResponse<object>.Ok(new { flow = (object?)null, nodes = Array.Empty<object>() });
        var flow = await _ctx.AFLOW.FindAsync(flowId);
        var nodes = await _ctx.AFLOWN.Where(n => n.FlowId == flowId).OrderBy(n => n.FNodeNo).ToListAsync();
        return ApiResponse<object>.Ok(new { flow, nodes });
    }

    [AllowAnonymous][HttpGet("flow-templates")]
    public async Task<ApiResponse<object>> GetFlowTemplates()
    {
        var items = await _ctx.AFLOW.Where(f => f.IsPublic && f.TempleteState != "PDM_STATE1" && (f.FlowClass == "PDM_FLOWTEMP1" || f.FlowClass == "PDM_FLOWTEMP3")).OrderByDescending(f => f.Id).ToListAsync();
        return ApiResponse<object>.Ok(new { items });
    }

    [AllowAnonymous][HttpGet("signing-users")]
    public async Task<ApiResponse<object>> GetSigningUsers()
    {
        var all = await _ctx.AUSR.Select(u => new { u.Account, u.AccountName }).ToListAsync();
        return ApiResponse<object>.Ok(new { items = all });
    }

    [HttpPost("{id}/start-flow")]
    public async Task<ApiResponse<object>> StartFlow(int id, [FromBody] StartFlowDto dto)
    {
        var p = await _ctx.PSND.FindAsync(id);
        if (p == null) return ApiResponse<object>.Fail("发放单不存在", 404);
        if (!string.IsNullOrEmpty(p.FlowCode)) return ApiResponse<object>.Fail("已存在审批流程");
        var tpl = await _ctx.AFLOW.FindAsync(dto.FlowTemplateId) ?? throw new Exception("模板不存在");
        var tns = await _ctx.AFLOWN.Where(n => n.FlowId == dto.FlowTemplateId).OrderBy(n => n.FNodeNo).ToListAsync();
        var userName = User.FindFirst("Account")?.Value ?? "";
        var flow = new AFLOW { FlowName = "发放审批流程", FlowCode = "FL" + DateTime.Now.ToString("yyyyMMddHHmmss"), FlowDesc = $"发放单：{p.SendName}", IsTemplete = false, IsHaveObject = await _ctx.PSNDOBJ.AnyAsync(o => o.PSNDId == id), FlowState = "PDM_FLOWSTATE1", ObjectClass = "PSND", ObjectId = id.ToString(), Creator = userName, CreateDate = DateTime.Now };
        _ctx.AFLOW.Add(flow); await _ctx.SaveChangesAsync();
        foreach (var tn in tns)
            _ctx.AFLOWN.Add(new AFLOWN { FlowId = flow.Id, FNodeNo = tn.FNodeNo, FNodeName = tn.FNodeName, Checker = tn.Checker, CheckRole = tn.CheckRole, IsCanSelect = tn.IsCanSelect, HaveTask = tn.HaveTask, FNodeEvent = tn.FNodeEvent, FNodeState = "PDM_FLOWNODESTATE1", Creator = userName, CreateDate = DateTime.Now });
        p.FlowCode = flow.Id.ToString(); p.State = "PDM_STATE2";
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { flowId = flow.Id });
    }

    [HttpPost("{id}/submit-flow")]
    public async Task<ApiResponse<object>> SubmitFlow(int id)
    {
        var p = await _ctx.PSND.FindAsync(id); if (p == null || string.IsNullOrEmpty(p.FlowCode) || !int.TryParse(p.FlowCode, out var fid)) return ApiResponse<object>.Fail("流程异常");
        var fn = await _ctx.AFLOWN.FirstOrDefaultAsync(n => n.FlowId == fid && n.FNodeNo == 1); if (fn == null || fn.FNodeState != "PDM_FLOWNODESTATE1") return ApiResponse<object>.Fail("已发起");
        var userName = User.FindFirst("Account")?.Value ?? "";
        fn.Checker = userName; fn.RealyChecker = userName; fn.CheckerResult = "发起"; fn.CheckDate = DateTime.Now; fn.FNodeState = "PDM_FLOWNODESTATE2";
        p.State = "PDM_STATE3";
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    [HttpPost("{id}/sign-node")]
    public async Task<ApiResponse<object>> SignNode(int id, [FromBody] SignNodeDto dto)
    {
        var p = await _ctx.PSND.FindAsync(id); if (p == null || string.IsNullOrEmpty(p.FlowCode) || !int.TryParse(p.FlowCode, out var fid)) return ApiResponse<object>.Fail("流程异常");
        var n = await _ctx.AFLOWN.FirstOrDefaultAsync(x => x.Id == dto.NodeId && x.FlowId == fid); if (n == null || n.FNodeState != "PDM_FLOWNODESTATE1") return ApiResponse<object>.Fail("节点已签署");
        n.RealyChecker = User.FindFirst("Account")?.Value ?? ""; n.CheckerResult = dto.Result ?? "同意"; n.CheckerDesc = dto.Desc ?? ""; n.CheckDate = DateTime.Now; n.FNodeState = "PDM_FLOWNODESTATE2";
        var allDone = !await _ctx.AFLOWN.AnyAsync(x => x.FlowId == fid && x.FNodeState == "PDM_FLOWNODESTATE1");
        if (allDone) p.State = "PDM_STATE4";
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { allDone });
    }

    [HttpPost("{id}/revoke-sign")]
    public async Task<ApiResponse<object>> RevokeSign(int id, [FromBody] SignNodeDto dto)
    {
        var p = await _ctx.PSND.FindAsync(id); if (p == null || string.IsNullOrEmpty(p.FlowCode) || !int.TryParse(p.FlowCode, out var fid)) return ApiResponse<object>.Fail("流程异常");
        var n = await _ctx.AFLOWN.FirstOrDefaultAsync(x => x.Id == dto.NodeId && x.FlowId == fid); if (n == null || n.FNodeNo == 1) return ApiResponse<object>.Fail("不能撤销");
        if (n.RealyChecker != (User.FindFirst("Account")?.Value ?? "")) return ApiResponse<object>.Fail("只有签署人本人才能撤销");
        n.CheckerResult = null; n.CheckerDesc = null; n.CheckDate = null; n.RealyChecker = null; n.FNodeState = "PDM_FLOWNODESTATE1";
        p.State = "PDM_STATE3";
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    [HttpDelete("{id}/flow")]
    public async Task<ApiResponse<object>> DeleteFlow(int id)
    {
        var p = await _ctx.PSND.FindAsync(id); if (p == null || string.IsNullOrEmpty(p.FlowCode) || !int.TryParse(p.FlowCode, out var fid)) return ApiResponse<object>.Fail("流程异常");
        if (await _ctx.AFLOWN.AnyAsync(n => n.FlowId == fid && n.FNodeNo != 1 && n.FNodeState != "PDM_FLOWNODESTATE1")) return ApiResponse<object>.Fail("流程已执行");
        var ns = await _ctx.AFLOWN.Where(n => n.FlowId == fid).ToListAsync(); _ctx.AFLOWN.RemoveRange(ns);
        var f = await _ctx.AFLOW.FindAsync(fid); if (f != null) _ctx.AFLOW.Remove(f);
        p.FlowCode = null; p.State = "PDM_STATE1";
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    public class StartFlowDto { public int FlowTemplateId { get; set; } }
    public class SignNodeDto { public int NodeId { get; set; } public string? Result { get; set; } public string? Desc { get; set; } }
    public class CollectObjDto { public string ObjectClass { get; set; } = ""; public string ObjectId { get; set; } = ""; public string? ObjectVersion { get; set; } }

    private class ColumnSchema { public string COLUMN_NAME { get; set; } = ""; public string COLUMN_COMMENT { get; set; } = ""; }
}
