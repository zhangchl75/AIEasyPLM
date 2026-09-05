using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PROJController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PROJController(PlmDbContext ctx) => _ctx = ctx;

    // ====== PROJ 主表 CRUD ======

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? keyword = null,
        [FromQuery] string? projectClass = null, [FromQuery] string? state = null)
    {
        var q = _ctx.PROJ.AsQueryable();
        if (!string.IsNullOrEmpty(projectClass))
            q = q.Where(x => x.ProjectClass == projectClass);
        if (!string.IsNullOrEmpty(state))
            q = q.Where(x => x.State == state);
        if (!string.IsNullOrEmpty(keyword))
            q = q.Where(x =>
                (x.ProjectCode != null && x.ProjectCode.Contains(keyword)) ||
                (x.ProjectName != null && x.ProjectName.Contains(keyword)) ||
                (x.ProjectDesc != null && x.ProjectDesc.Contains(keyword)) ||
                (x.ProjectPreson != null && x.ProjectPreson.Contains(keyword)));
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.CreateDate)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new { items, total, page, pageSize });
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<PROJ>> Get(int id)
    {
        var e = await _ctx.PROJ.FindAsync(id);
        return e == null ? ApiResponse<PROJ>.Fail("Not found", 404) : ApiResponse<PROJ>.Ok(e);
    }

    [HttpPost]
    public async Task<ApiResponse<PROJ>> Create([FromBody] PROJ e)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        e.Creator = userName;
        e.CreateDate = DateTime.Now;

        // 自动生成项目编号
        if (string.IsNullOrEmpty(e.ProjectCode))
            e.ProjectCode = "PJ" + DateTime.Now.ToString("yyyyMMddHHmmss");

        // 默认值
        e.State ??= "PDM_STATE1";
        e.ProjectLevel ??= "PDM_CHANGELEVEL_TYPE3";
        e.ProjectRisk ??= "PDM_CHANGELEVEL_TYPE3";
        e.ProjectClass ??= "PDM_PROJECTSTATE1";
        e.ProjectSchedule ??= "PDM_PROJECTSTATE1";
        e.IsColse ??= false;
        e.ProjectPreson ??= userName;

        _ctx.PROJ.Add(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PROJ>.Ok(e);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<PROJ>> Update(int id, [FromBody] PROJ e)
    {
        var x = await _ctx.PROJ.FindAsync(id);
        if (x == null) return ApiResponse<PROJ>.Fail("Not found", 404);

        // 保留不可修改的字段
        var originalCreator = x.Creator;
        var originalCreateDate = x.CreateDate;
        var originalCode = x.ProjectCode;

        _ctx.Entry(x).CurrentValues.SetValues(e);
        x.Id = id;
        x.Creator = originalCreator;
        x.CreateDate = originalCreateDate;
        x.ProjectCode = originalCode;
        x.Updator = User.FindFirst("Account")?.Value ?? "";
        x.UpdateDate = DateTime.Now;

        await _ctx.SaveChangesAsync();
        return ApiResponse<PROJ>.Ok(x);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var x = await _ctx.PROJ.FindAsync(id);
        if (x == null) return ApiResponse<bool>.Fail("项目不存在", 404);

        // 已执行审批流程的不能删除
        if (!string.IsNullOrEmpty(x.FlowCode))
            return ApiResponse<bool>.Fail("当前项目已执行审批流程，不能删除");

        // 只有 PDM_STATE1 状态才能删除
        if (x.State != "PDM_STATE1")
            return ApiResponse<bool>.Fail("当前项目状态不允许删除");

        // 删除关联对象
        var objs = await _ctx.PROJOBJ.Where(o => o.PROJId == id).ToListAsync();
        _ctx.PROJOBJ.RemoveRange(objs);

        // 删除团队成员
        var team = await _ctx.PROJTEAM.Where(t => t.PROJId == id).ToListAsync();
        _ctx.PROJTEAM.RemoveRange(team);

        // 删除附件
        var aths = await _ctx.PDMATH.Where(a => a.AthClass == "PROJ" && a.ObjectId == id).ToListAsync();
        _ctx.PDMATH.RemoveRange(aths);

        // 删除项目
        _ctx.PROJ.Remove(x);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    // ====== 表配置（ACLN 驱动） ======

    [HttpGet("table-config")]
    [AllowAnonymous]
    public async Task<ApiResponse<object>> GetTableConfig()
    {
        // 自动导入缺失的列 Schema
        await ImportColumnsFromSchema("PROJ");

        var cols = await _ctx.ACLN
            .Where(a => a.tablename == "PROJ")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID, a.columnname, a.chname, a.isvisable, a.displayindex, a.colwidth, a.isfix, a.isreadonly, a.RuleNo, a.RuleDisplay, a.ResultDisplay, a.IsNeed, a.IsNotNull, a.IsKey, a.IsHead, a.IsSum, a.IsChange, a.DefaultValue })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { columns = cols });
    }

    private async Task ImportColumnsFromSchema(string tableName)
    {
        try
        {
            int existingCount = await _ctx.ACLN.Where(a => a.tablename == tableName).CountAsync();
            if (existingCount > 0) return;

            var sql = $"SELECT c.column_name AS \"COLUMN_NAME\", c.data_type AS \"DATA_TYPE\", col_description((c.table_schema||'.'||c.table_name)::regclass, c.ordinal_position) AS \"COLUMN_COMMENT\" FROM information_schema.columns c WHERE c.table_schema='public' AND c.table_name=LOWER('{tableName}') ORDER BY c.ordinal_position";
            var cols = await _ctx.Database.SqlQueryRaw<ColumnSchema>(sql).ToListAsync();

            int idx = 1;
            foreach (var c in cols)
            {
                _ctx.ACLN.Add(new ACLN
                {
                    ID = $"{tableName} {c.COLUMN_NAME}",
                    tablename = tableName,
                    columnname = c.COLUMN_NAME,
                    chname = string.IsNullOrEmpty(c.COLUMN_COMMENT) ? c.COLUMN_NAME : c.COLUMN_COMMENT,
                    isvisable = c.COLUMN_NAME != "FromObject" && c.COLUMN_NAME != "FromId",
                    displayindex = idx,
                    colwidth = c.COLUMN_NAME.Contains("Desc") || c.COLUMN_NAME.Contains("Name") ? 160 : (c.COLUMN_NAME.Contains("Date") ? 140 : 100),
                    isfix = false,
                    isreadonly = c.COLUMN_NAME == "Id" || c.COLUMN_NAME == "Creator" || c.COLUMN_NAME == "CreateDate",
                    IsNotNull = c.COLUMN_NAME == "ProjectCode" || c.COLUMN_NAME == "ProjectName"
                });
                idx++;
            }
            await _ctx.SaveChangesAsync();
        }
        catch { /* 静默失败，不影响主流程 */ }
    }

    // ====== PROJOBJ 关联对象管理 ======

    [HttpGet("{id}/objects")]
    public async Task<ApiResponse<object>> GetObjects(int id)
    {
        // 查询 PROJOBJ 数据
        var projObjs = await _ctx.PROJOBJ
            .Where(o => o.PROJId == id)
            .OrderBy(o => o.Id)
            .ToListAsync();

        if (projObjs.Count == 0)
            return ApiResponse<object>.Ok(new { items = Array.Empty<object>(), total = 0 });

        // 分别获取 PDMAT 和 PDDFL 关联数据
        var partIds = projObjs.Where(o => o.ObjectClass == "PDMAT" && int.TryParse(o.ObjectId, out _))
            .Select(o => int.Parse(o.ObjectId!)).Distinct().ToList();
        var docIds = projObjs.Where(o => o.ObjectClass == "PDDFL" && int.TryParse(o.ObjectId, out _))
            .Select(o => int.Parse(o.ObjectId!)).Distinct().ToList();

        var parts = partIds.Count > 0
            ? await _ctx.PDMAT.Where(m => partIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id)
            : new Dictionary<int, PDMAT>();
        var docs = docIds.Count > 0
            ? await _ctx.PDDFL.Where(d => docIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id)
            : new Dictionary<int, PDDFL>();

        // 获取版本信息
        var partVers = partIds.Count > 0
            ? await _ctx.PDMVE.Where(v => v.PDMATId.HasValue && partIds.Contains(v.PDMATId.Value) && v.State != null).ToListAsync()
            : new List<PDMVE>();
        var docVers = docIds.Count > 0
            ? await _ctx.PDDVE.Where(v => v.PDDFLId.HasValue && docIds.Contains(v.PDDFLId.Value) && v.State != null).ToListAsync()
            : new List<PDDVE>();

        // 拼装视图结果
        var result = projObjs.Select(obj =>
        {
            string? objectCode = null, objectName = null, objectType = null, objectDirCode = null;
            string? owner = null, lastVersion = null, updator = null, state = "";
            DateTime? updateDate = null;
            bool? checkoutStatus = null;

            if (obj.ObjectClass == "PDMAT" && int.TryParse(obj.ObjectId, out var partId) && parts.ContainsKey(partId))
            {
                var m = parts[partId];
                objectCode = m.ICode; objectName = m.IName; objectType = m.IType;
                objectDirCode = m.DirCode; owner = m.Owner; lastVersion = m.LastVersion;
                updateDate = m.UpdateDate; updator = m.Updator; checkoutStatus = m.CheckoutStatus;
                var ver = partVers.FirstOrDefault(v => v.PDMATId == partId && v.Version == obj.ObjectVer);
                if (ver != null) state = ver.State ?? "";
            }
            else if (obj.ObjectClass == "PDDFL" && int.TryParse(obj.ObjectId, out var docId) && docs.ContainsKey(docId))
            {
                var d = docs[docId];
                objectCode = d.FileNo; objectName = d.FileName; objectType = d.FileClassCode;
                objectDirCode = d.DirCode; owner = d.Owner; lastVersion = d.LastVersion;
                updateDate = d.UpdateDate; updator = d.Updator; checkoutStatus = d.CheckoutStatus;
                var ver = docVers.FirstOrDefault(v => v.PDDFLId == docId && v.Version == obj.ObjectVer);
                if (ver != null) state = ver.State ?? "";
            }

            return new
            {
                obj.Id, obj.PROJId, obj.ObjectClass, obj.ObjectId, obj.ObjectVer, obj.ObjectDirId,
                obj.ObjectDesc, obj.ResultState, obj.Creator, obj.CreateDate, obj.Remark,
                ObjectCode = objectCode, ObjectName = objectName, ObjectType = objectType,
                ObjectDirCode = objectDirCode, Owner = owner, LastVersion = lastVersion,
                UpdateDate = updateDate, Updator = updator, CheckoutStatus = checkoutStatus,
                State = state
            };
        }).ToList();

        return ApiResponse<object>.Ok(new { items = result, total = result.Count });
    }

    [HttpPost("{id}/objects")]
    public async Task<ApiResponse<PROJOBJ>> AddObject(int id, [FromBody] PROJOBJ obj)
    {
        var x = await _ctx.PROJ.FindAsync(id);
        if (x == null) return ApiResponse<PROJOBJ>.Fail("项目不存在", 404);

        // 检查重复
        var exists = await _ctx.PROJOBJ.AnyAsync(o =>
            o.PROJId == id && o.ObjectClass == obj.ObjectClass && o.ObjectId == obj.ObjectId);
        if (exists) return ApiResponse<PROJOBJ>.Fail("该对象已关联到本项目");

        var userName = User.FindFirst("Account")?.Value ?? "";
        obj.PROJId = id;
        obj.Creator = userName;
        obj.CreateDate = DateTime.Now;

        _ctx.PROJOBJ.Add(obj);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PROJOBJ>.Ok(obj);
    }

    [HttpPut("{id}/objects/{objId}")]
    public async Task<ApiResponse<PROJOBJ>> UpdateObject(int id, int objId, [FromBody] PROJOBJ e)
    {
        var obj = await _ctx.PROJOBJ.FirstOrDefaultAsync(o => o.Id == objId && o.PROJId == id);
        if (obj == null) return ApiResponse<PROJOBJ>.Fail("关联对象不存在", 404);

        if (e.ObjectDesc != null) obj.ObjectDesc = e.ObjectDesc;
        if (e.ResultState != null) obj.ResultState = e.ResultState;
        if (e.Remark != null) obj.Remark = e.Remark;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PROJOBJ>.Ok(obj);
    }

    [HttpDelete("{id}/objects/{objId}")]
    public async Task<ApiResponse<bool>> RemoveObject(int id, int objId)
    {
        var obj = await _ctx.PROJOBJ.FirstOrDefaultAsync(o => o.Id == objId && o.PROJId == id);
        if (obj == null) return ApiResponse<bool>.Fail("关联对象不存在", 404);

        _ctx.PROJOBJ.Remove(obj);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    // ====== PROJTEAM 团队成员管理 ======

    [HttpGet("{id}/team")]
    public async Task<ApiResponse<object>> GetTeam(int id)
    {
        var team = await _ctx.PROJTEAM
            .Where(t => t.PROJId == id)
            .OrderBy(t => t.Id)
            .ToListAsync();

        // JOIN AUSR 获取人员姓名
        var accounts = team.Select(t => t.Account).Where(a => !string.IsNullOrEmpty(a)).Distinct().ToList();
        var userMap = accounts.Count > 0
            ? await _ctx.AUSR.Where(u => accounts.Contains(u.Account))
                .ToDictionaryAsync(u => u.Account, u => u.AccountName ?? u.Account)
            : new Dictionary<string, string>();

        var result = team.Select(t => new
        {
            t.Id, t.PROJId, t.Account, t.ProjectRole, t.CreateDate, t.Creator, t.Remak,
            AccountName = !string.IsNullOrEmpty(t.Account) && userMap.ContainsKey(t.Account) ? userMap[t.Account] : t.Account
        }).ToList();

        return ApiResponse<object>.Ok(new { items = result });
    }

    [HttpPost("{id}/team")]
    public async Task<ApiResponse<PROJTEAM>> AddTeamMember(int id, [FromBody] PROJTEAM member)
    {
        var x = await _ctx.PROJ.FindAsync(id);
        if (x == null) return ApiResponse<PROJTEAM>.Fail("项目不存在", 404);

        // 检查重复
        var exists = await _ctx.PROJTEAM.AnyAsync(t =>
            t.PROJId == id && t.Account == member.Account);
        if (exists) return ApiResponse<PROJTEAM>.Fail("该成员已在项目团队中");

        var userName = User.FindFirst("Account")?.Value ?? "";
        member.PROJId = id;
        member.Creator = userName;
        member.CreateDate = DateTime.Now;

        _ctx.PROJTEAM.Add(member);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PROJTEAM>.Ok(member);
    }

    [HttpPut("{id}/team/{memberId}")]
    public async Task<ApiResponse<PROJTEAM>> UpdateTeamMember(int id, int memberId, [FromBody] PROJTEAM e)
    {
        var member = await _ctx.PROJTEAM.FirstOrDefaultAsync(t => t.Id == memberId && t.PROJId == id);
        if (member == null) return ApiResponse<PROJTEAM>.Fail("团队成员不存在", 404);

        if (e.ProjectRole != null) member.ProjectRole = e.ProjectRole;
        if (e.Account != null) member.Account = e.Account;
        if (e.Remak != null) member.Remak = e.Remak;
        await _ctx.SaveChangesAsync();
        return ApiResponse<PROJTEAM>.Ok(member);
    }

    [HttpDelete("{id}/team/{memberId}")]
    public async Task<ApiResponse<bool>> RemoveTeamMember(int id, int memberId)
    {
        var member = await _ctx.PROJTEAM.FirstOrDefaultAsync(t => t.Id == memberId && t.PROJId == id);
        if (member == null) return ApiResponse<bool>.Fail("团队成员不存在", 404);

        _ctx.PROJTEAM.Remove(member);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    // ====== 审批流 ======

    [AllowAnonymous][HttpGet("{id}/flow")]
    public async Task<ApiResponse<object>> GetFlow(int id)
    {
        var proj = await _ctx.PROJ.FindAsync(id);
        if (proj == null || string.IsNullOrEmpty(proj.FlowCode))
            return ApiResponse<object>.Ok(new { flow = (object?)null, nodes = Array.Empty<object>() });

        if (!int.TryParse(proj.FlowCode, out var flowId))
            return ApiResponse<object>.Ok(new { flow = (object?)null, nodes = Array.Empty<object>() });

        var flow = await _ctx.AFLOW.FindAsync(flowId);
        var nodes = await _ctx.AFLOWN.Where(n => n.FlowId == flowId).OrderBy(n => n.FNodeNo).ToListAsync();
        return ApiResponse<object>.Ok(new { flow, nodes });
    }

    [AllowAnonymous][HttpGet("flow-templates")]
    public async Task<ApiResponse<object>> GetFlowTemplates()
    {
        var items = await _ctx.AFLOW
            .Where(f => f.IsPublic && f.TempleteState != "PDM_STATE1"
                && (f.FlowClass == "PDM_FLOWTEMP1" || f.FlowClass == "PDM_FLOWTEMP4"))
            .OrderByDescending(f => f.Id)
            .ToListAsync();
        return ApiResponse<object>.Ok(new { items });
    }

    [AllowAnonymous][HttpGet("signing-users")]
    public async Task<ApiResponse<object>> GetSigningUsers()
    {
        var authCodes = await _ctx.AUTHVAL
            .Where(av => av.AuthCode != null && av.AuthCode.Contains("CHK"))
            .Select(av => av.Account)
            .Distinct()
            .ToListAsync();
        if (authCodes.Count == 0)
        {
            var all = await _ctx.AUSR.Select(u => new { u.Account, u.AccountName }).ToListAsync();
            return ApiResponse<object>.Ok(new { items = all });
        }
        var users = await _ctx.AUSR.Where(u => authCodes.Contains(u.Account))
            .Select(u => new { u.Account, u.AccountName }).ToListAsync();
        return ApiResponse<object>.Ok(new { items = users });
    }

    [HttpPost("{id}/start-flow")]
    public async Task<ApiResponse<object>> StartFlow(int id, [FromBody] StartFlowDto dto)
    {
        var proj = await _ctx.PROJ.FindAsync(id);
        if (proj == null) return ApiResponse<object>.Fail("项目不存在", 404);
        if (!string.IsNullOrEmpty(proj.FlowCode)) return ApiResponse<object>.Fail("已存在审批流程");

        var template = await _ctx.AFLOW.FindAsync(dto.FlowTemplateId);
        if (template == null) return ApiResponse<object>.Fail("流程模板不存在", 404);

        var templateNodes = await _ctx.AFLOWN.Where(n => n.FlowId == dto.FlowTemplateId).OrderBy(n => n.FNodeNo).ToListAsync();
        if (templateNodes.Count == 0) return ApiResponse<object>.Fail("流程模板没有节点");

        var userName = User.FindFirst("Account")?.Value ?? "";
        var flowCode = "FL" + DateTime.Now.ToString("yyMMddHHmmss");

        var flow = new AFLOW
        {
            FlowName = "项目审批流程",
            FlowCode = flowCode,
            FlowDesc = $"项目：{proj.ProjectName}",
            IsTemplete = false,
            IsHaveObject = await _ctx.PROJOBJ.AnyAsync(o => o.PROJId == id),
            FlowState = "PDM_FLOWSTATE1",
            ObjectClass = "PROJ",
            ObjectId = id.ToString(),
            Creator = userName,
            CreateDate = DateTime.Now
        };
        _ctx.AFLOW.Add(flow);
        await _ctx.SaveChangesAsync();

        // 复制模板节点
        foreach (var tn in templateNodes)
        {
            _ctx.AFLOWN.Add(new AFLOWN
            {
                FlowId = flow.Id,
                FNodeNo = tn.FNodeNo,
                FNodeName = tn.FNodeName,
                Checker = tn.Checker,
                CheckRole = tn.CheckRole,
                IsCanSelect = tn.IsCanSelect,
                HaveTask = tn.HaveTask,
                FNodeEvent = tn.FNodeEvent,
                FNodeState = "PDM_FLOWNODESTATE1",
                Creator = userName,
                CreateDate = DateTime.Now,
                Remark = proj.ProjectLevel
            });
        }

        // 更新项目
        proj.FlowCode = flow.Id.ToString();
        proj.State = "PDM_STATE2";
        await _ctx.SaveChangesAsync();

        return ApiResponse<object>.Ok(new { flowId = flow.Id });
    }

    [HttpPost("{id}/submit-flow")]
    public async Task<ApiResponse<object>> SubmitFlow(int id)
    {
        var proj = await _ctx.PROJ.FindAsync(id);
        if (proj == null) return ApiResponse<object>.Fail("项目不存在", 404);
        if (string.IsNullOrEmpty(proj.FlowCode) || !int.TryParse(proj.FlowCode, out var flowId))
            return ApiResponse<object>.Fail("未找到审批流程");

        var firstNode = await _ctx.AFLOWN.FirstOrDefaultAsync(n => n.FlowId == flowId && n.FNodeNo == 1);
        if (firstNode == null) return ApiResponse<object>.Fail("流程节点异常");
        if (firstNode.FNodeState != "PDM_FLOWNODESTATE1") return ApiResponse<object>.Fail("已发起过流程");

        var userName = User.FindFirst("Account")?.Value ?? "";
        firstNode.Checker = userName;
        firstNode.RealyChecker = userName;
        firstNode.CheckerResult = "发起";
        firstNode.CheckDate = DateTime.Now;
        firstNode.CheckerDesc = proj.ProjectName;
        firstNode.FNodeState = "PDM_FLOWNODESTATE2";

        proj.State = "PDM_STATE3";
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    [HttpPost("{id}/sign-node")]
    public async Task<ApiResponse<object>> SignNode(int id, [FromBody] SignNodeDto dto)
    {
        var proj = await _ctx.PROJ.FindAsync(id);
        if (proj == null) return ApiResponse<object>.Fail("项目不存在", 404);
        if (string.IsNullOrEmpty(proj.FlowCode) || !int.TryParse(proj.FlowCode, out var flowId))
            return ApiResponse<object>.Fail("未找到审批流程");

        var node = await _ctx.AFLOWN.FirstOrDefaultAsync(n => n.Id == dto.NodeId && n.FlowId == flowId);
        if (node == null) return ApiResponse<object>.Fail("节点不存在");
        if (node.FNodeState != "PDM_FLOWNODESTATE1") return ApiResponse<object>.Fail("节点已签署");

        var userName = User.FindFirst("Account")?.Value ?? "";
        node.RealyChecker = userName;
        node.CheckerResult = dto.Result ?? "同意";
        node.CheckerDesc = dto.Desc ?? "";
        node.CheckDate = DateTime.Now;
        node.FNodeState = "PDM_FLOWNODESTATE2";

        // 检查是否所有节点都签署完成
        var allDone = !await _ctx.AFLOWN.AnyAsync(n => n.FlowId == flowId && n.FNodeState == "PDM_FLOWNODESTATE1");
        if (allDone)
        {
            proj.State = "PDM_STATE4";
        }

        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { allDone });
    }

    [HttpPost("{id}/revoke-sign")]
    public async Task<ApiResponse<object>> RevokeSign(int id, [FromBody] SignNodeDto dto)
    {
        var proj = await _ctx.PROJ.FindAsync(id);
        if (proj == null) return ApiResponse<object>.Fail("项目不存在", 404);
        if (string.IsNullOrEmpty(proj.FlowCode) || !int.TryParse(proj.FlowCode, out var flowId))
            return ApiResponse<object>.Fail("未找到审批流程");

        var node = await _ctx.AFLOWN.FirstOrDefaultAsync(n => n.Id == dto.NodeId && n.FlowId == flowId);
        if (node == null) return ApiResponse<object>.Fail("节点不存在");
        if (node.FNodeNo == 1) return ApiResponse<object>.Fail("发起节点不能撤销");

        var userName = User.FindFirst("Account")?.Value ?? "";
        if (node.RealyChecker != userName) return ApiResponse<object>.Fail("只有签署人本人才能撤销");

        node.CheckerResult = null;
        node.CheckerDesc = null;
        node.CheckDate = null;
        node.RealyChecker = null;
        node.FNodeState = "PDM_FLOWNODESTATE1";
        proj.State = "PDM_STATE3";
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    [HttpPost("{id}/return-node")]
    public async Task<ApiResponse<object>> ReturnNode(int id, [FromBody] SignNodeDto dto)
    {
        var proj = await _ctx.PROJ.FindAsync(id);
        if (proj == null) return ApiResponse<object>.Fail("项目不存在", 404);
        if (string.IsNullOrEmpty(proj.FlowCode) || !int.TryParse(proj.FlowCode, out var flowId))
            return ApiResponse<object>.Fail("未找到审批流程");

        var node = await _ctx.AFLOWN.FirstOrDefaultAsync(n => n.Id == dto.NodeId && n.FlowId == flowId);
        if (node == null) return ApiResponse<object>.Fail("节点不存在");

        var userName = User.FindFirst("Account")?.Value ?? "";
        node.RealyChecker = userName;
        node.CheckerResult = "退回";
        node.CheckerDesc = dto.Desc ?? "";
        node.CheckDate = DateTime.Now;
        node.FNodeState = "PDM_FLOWNODESTATE3";

        // 将后续节点复位
        var laterNodes = await _ctx.AFLOWN.Where(n => n.FlowId == flowId && n.FNodeNo > node.FNodeNo).ToListAsync();
        foreach (var ln in laterNodes)
        {
            ln.CheckerResult = null; ln.CheckerDesc = null; ln.CheckDate = null;
            ln.RealyChecker = null; ln.FNodeState = "PDM_FLOWNODESTATE1";
        }

        proj.State = "PDM_STATE3";
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    [HttpPut("{id}/choose-checker")]
    public async Task<ApiResponse<object>> ChooseChecker(int id, [FromBody] ChooseCheckerDto dto)
    {
        var proj = await _ctx.PROJ.FindAsync(id);
        if (proj == null) return ApiResponse<object>.Fail("项目不存在", 404);
        if (string.IsNullOrEmpty(proj.FlowCode) || !int.TryParse(proj.FlowCode, out var flowId))
            return ApiResponse<object>.Fail("未找到审批流程");

        var node = await _ctx.AFLOWN.FirstOrDefaultAsync(n => n.Id == dto.NodeId && n.FlowId == flowId);
        if (node == null) return ApiResponse<object>.Fail("节点不存在");
        if (node.FNodeState != "PDM_FLOWNODESTATE1") return ApiResponse<object>.Fail("节点已签署，不能更改签署人");
        if (node.IsCanSelect != true) return ApiResponse<object>.Fail("此节点不允许选择签署人");

        node.Checker = dto.Checker;
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    [HttpDelete("{id}/flow")]
    public async Task<ApiResponse<object>> DeleteFlow(int id)
    {
        var proj = await _ctx.PROJ.FindAsync(id);
        if (proj == null) return ApiResponse<object>.Fail("项目不存在", 404);
        if (string.IsNullOrEmpty(proj.FlowCode) || !int.TryParse(proj.FlowCode, out var flowId))
            return ApiResponse<object>.Fail("未找到审批流程");

        // 已执行的流程不能删除
        var executed = await _ctx.AFLOWN.AnyAsync(n => n.FlowId == flowId && n.FNodeNo != 1 && n.FNodeState != "PDM_FLOWNODESTATE1");
        if (executed) return ApiResponse<object>.Fail("流程已执行，不能删除");

        var nodes = await _ctx.AFLOWN.Where(n => n.FlowId == flowId).ToListAsync();
        _ctx.AFLOWN.RemoveRange(nodes);

        var flow = await _ctx.AFLOW.FindAsync(flowId);
        if (flow != null) _ctx.AFLOW.Remove(flow);

        proj.FlowCode = null;
        proj.State = "PDM_STATE1";
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    // ====== 任务工作量统计 ======

    [AllowAnonymous][HttpGet("task-workload")]
    public async Task<ApiResponse<object>> GetTaskWorkload(
        [FromQuery] string? startDate = null, [FromQuery] string? endDate = null)
    {
        var today = DateTime.Today;
        var start = string.IsNullOrEmpty(startDate)
            ? new DateTime(today.Year, today.Month, 1)
            : DateTime.Parse(startDate);
        var end = string.IsNullOrEmpty(endDate)
            ? today
            : DateTime.Parse(endDate).AddDays(1); // 包含当天

        // UNION: Receiver / Sender / Creator → 去重按 Account 汇总
        var receiverTasks = _ctx.PTASK
            .Where(t => t.Receiver != null && t.Receiver != "" && t.CreateDate >= start && t.CreateDate < end)
            .Select(t => new { t.Id, t.ManHour, t.State, Account = t.Receiver! });
        var senderTasks = _ctx.PTASK
            .Where(t => t.Sender != null && t.Sender != "" && t.CreateDate >= start && t.CreateDate < end)
            .Select(t => new { t.Id, t.ManHour, t.State, Account = t.Sender! });
        var creatorTasks = _ctx.PTASK
            .Where(t => t.Creator != null && t.Creator != "" && t.CreateDate >= start && t.CreateDate < end)
            .Select(t => new { t.Id, t.ManHour, t.State, Account = t.Creator! });

        var allTasks = await receiverTasks
            .Union(senderTasks)
            .Union(creatorTasks)
            .ToListAsync();

        var grouped = allTasks
            .GroupBy(t => t.Account)
            .Select(g => new
            {
                Account = g.Key,
                TaskCount = g.Select(t => t.Id).Distinct().Count(),
                TotalManHour = g.Where(t => t.ManHour.HasValue).Select(t => t.Id).Distinct()
                    .Sum(id => g.First(t => t.Id == id).ManHour ?? 0),
                CompletedCount = g.Select(t => t.Id).Distinct()
                    .Count(id => g.First(t => t.Id == id).State == "PDM_TASKSTATE5"),
                InProgressCount = g.Select(t => t.Id).Distinct()
                    .Count(id => g.First(t => t.Id == id).State == "PDM_TASKSTATE2"),
                NotStartedCount = g.Select(t => t.Id).Distinct()
                    .Count(id => g.First(t => t.Id == id).State == "PDM_TASKSTATE1"),
                OtherCount = g.Select(t => t.Id).Distinct()
                    .Count(id => !new[] { "PDM_TASKSTATE5", "PDM_TASKSTATE2", "PDM_TASKSTATE1" }
                        .Contains(g.First(t => t.Id == id).State ?? ""))
            })
            .OrderByDescending(g => g.TotalManHour)
            .ToList();

        // JOIN AUSR 获取姓名
        var accounts = grouped.Select(g => g.Account).Distinct().ToList();
        var userMap = accounts.Count > 0
            ? await _ctx.AUSR.Where(u => accounts.Contains(u.Account))
                .ToDictionaryAsync(u => u.Account, u => u.AccountName ?? u.Account)
            : new Dictionary<string, string>();

        var result = grouped.Select(g => new
        {
            g.Account,
            UserName = userMap.GetValueOrDefault(g.Account, g.Account),
            g.TaskCount,
            g.TotalManHour,
            g.CompletedCount,
            g.InProgressCount,
            g.NotStartedCount,
            g.OtherCount
        });

        return ApiResponse<object>.Ok(new { items = result });
    }

    [AllowAnonymous][HttpGet("task-workload-detail")]
    public async Task<ApiResponse<object>> GetTaskWorkloadDetail(
        [FromQuery] string account, [FromQuery] string? startDate = null, [FromQuery] string? endDate = null)
    {
        var today = DateTime.Today;
        var start = string.IsNullOrEmpty(startDate)
            ? new DateTime(today.Year, today.Month, 1)
            : DateTime.Parse(startDate);
        var end = string.IsNullOrEmpty(endDate)
            ? today
            : DateTime.Parse(endDate).AddDays(1);

        var tasks = await _ctx.PTASK
            .Where(t => (t.Receiver == account || t.Sender == account || t.Creator == account || t.ToReporter == account)
                && t.CreateDate >= start && t.CreateDate < end)
            .OrderBy(t => t.TaskLevel)
            .ThenBy(t => t.CreateDate)
            .ToListAsync();

        return ApiResponse<object>.Ok(new { items = tasks });
    }

    // ====== 任务管理 ======

    [AllowAnonymous][HttpGet("{id}/tasks")]
    public async Task<ApiResponse<object>> GetTasks(int id)
    {
        var tasks = await _ctx.PTASK
            .Where(t => t.FromClass == "PROJ" && t.FromId == id.ToString())
            .OrderBy(t => t.WBS)
            .ToListAsync();
        return ApiResponse<object>.Ok(new { items = tasks });
    }

    [HttpPost("{id}/tasks")]
    public async Task<ApiResponse<PTASK>> CreateTask(int id, [FromBody] PTASK task)
    {
        var proj = await _ctx.PROJ.FindAsync(id);
        if (proj == null) return ApiResponse<PTASK>.Fail("项目不存在", 404);

        var userName = User.FindFirst("Account")?.Value ?? "";
        task.FromClass = "PROJ";
        task.FromId = id.ToString();

        // 自动生成编号和 WBS
        if (string.IsNullOrEmpty(task.TaskCode))
            task.TaskCode = "TP" + DateTime.Now.ToString("yyyyMMddHHmmss");

        // 如果是根任务（PId 为 null 或 0）
        if (task.PId == null || task.PId == 0)
        {
            var rootCount = await _ctx.PTASK.CountAsync(t => t.FromClass == "PROJ" && t.FromId == id.ToString() && (t.PId == null || t.PId == 0));
            task.WBS = (rootCount + 1).ToString();
        }
        else
        {
            // 子任务：父任务的 WBS + "." + (兄弟数量+1)
            var parent = await _ctx.PTASK.FindAsync(task.PId);
            var siblings = await _ctx.PTASK.CountAsync(t => t.PId == task.PId && t.FromClass == "PROJ" && t.FromId == id.ToString());
            task.WBS = (parent?.WBS ?? "0") + "." + (siblings + 1);
        }

        task.State ??= "PDM_TASKSTATE1";
        task.TaskClass ??= "PDM_TASKNEME7";
        task.TaskLevel ??= proj.ProjectLevel ?? "PDM_CHANGELEVEL_TYPE3";
        task.Creator = userName;
        task.CreateDate = DateTime.Now;
        task.Sender ??= proj.ProjectPreson;

        _ctx.PTASK.Add(task);
        await _ctx.SaveChangesAsync();
        return ApiResponse<PTASK>.Ok(task);
    }

    [HttpPut("{id}/tasks/{taskId}")]
    public async Task<ApiResponse<PTASK>> UpdateTask(int id, int taskId, [FromBody] PTASK e)
    {
        var task = await _ctx.PTASK.FirstOrDefaultAsync(t => t.Id == taskId && t.FromClass == "PROJ" && t.FromId == id.ToString());
        if (task == null) return ApiResponse<PTASK>.Fail("任务不存在", 404);

        // 已接收或已派送的任务不能修改
        if (task.ReceivedDate != null) return ApiResponse<PTASK>.Fail("任务已被接收，不能修改");
        if (task.SenderDate != null) return ApiResponse<PTASK>.Fail("任务已派送，不能修改");

        // 只更新前端传来的字段
        if (e.TaskName != null) task.TaskName = e.TaskName;
        if (e.TaskDesc != null) task.TaskDesc = e.TaskDesc;
        if (e.Receiver != null) task.Receiver = e.Receiver;
        if (e.BeforeTask != null) task.BeforeTask = e.BeforeTask;
        if (e.ManHour != null) task.ManHour = e.ManHour;
        if (e.SetStartDate != null) task.SetStartDate = e.SetStartDate;
        if (e.SetCompleteDate != null) task.SetCompleteDate = e.SetCompleteDate;
        if (e.Milestone != null) task.Milestone = e.Milestone;
        if (e.Remark != null) task.Remark = e.Remark;
        if (e.TaskLevel != null) task.TaskLevel = e.TaskLevel;
        if (e.ProcessDesc != null) task.ProcessDesc = e.ProcessDesc;

        await _ctx.SaveChangesAsync();
        return ApiResponse<PTASK>.Ok(task);
    }

    [HttpDelete("{id}/tasks/{taskId}")]
    public async Task<ApiResponse<bool>> DeleteTask(int id, int taskId)
    {
        var task = await _ctx.PTASK.FirstOrDefaultAsync(t => t.Id == taskId && t.FromClass == "PROJ" && t.FromId == id.ToString());
        if (task == null) return ApiResponse<bool>.Fail("任务不存在", 404);

        // 级联删除子任务
        var children = await _ctx.PTASK.Where(t => t.PId == taskId).ToListAsync();
        foreach (var child in children)
        {
            await DeleteTaskRecursive(child.Id);
        }

        _ctx.PTASK.Remove(task);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    private async Task DeleteTaskRecursive(int taskId)
    {
        var children = await _ctx.PTASK.Where(t => t.PId == taskId).ToListAsync();
        foreach (var child in children)
            await DeleteTaskRecursive(child.Id);
        var task = await _ctx.PTASK.FindAsync(taskId);
        if (task != null) _ctx.PTASK.Remove(task);
    }

    [HttpPost("{id}/tasks/{taskId}/send")]
    public async Task<ApiResponse<object>> SendTask(int id, int taskId)
    {
        var task = await _ctx.PTASK.FirstOrDefaultAsync(t => t.Id == taskId && t.FromClass == "PROJ" && t.FromId == id.ToString());
        if (task == null) return ApiResponse<object>.Fail("任务不存在", 404);
        if (string.IsNullOrEmpty(task.Receiver)) return ApiResponse<object>.Fail("任务未指定接收人");
        if (task.ReceivedDate != null) return ApiResponse<object>.Fail("任务已被接收，不能重复派送");

        var userName = User.FindFirst("Account")?.Value ?? "";
        task.Sender = userName;
        task.SenderDate = DateTime.Now;
        task.State = "PDM_TASKSTATE1";

        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    public class StartFlowDto { public int FlowTemplateId { get; set; } }
    public class SignNodeDto { public int NodeId { get; set; } public string? Result { get; set; } public string? Desc { get; set; } }
    public class ChooseCheckerDto { public int NodeId { get; set; } public string Checker { get; set; } = ""; }

    private class ColumnSchema
    {
        public string COLUMN_NAME { get; set; } = "";
        public string DATA_TYPE { get; set; } = "";
        public string COLUMN_COMMENT { get; set; } = "";
    }
}
