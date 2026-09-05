using System.Text.Json;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class CHNGController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public CHNGController(PlmDbContext ctx) => _ctx = ctx;

    // ====== CHNG 主表 CRUD ======

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? keyword = null,
        [FromQuery] string? changeType = null)
    {
        var q = _ctx.CHNG.AsQueryable();
        if (!string.IsNullOrEmpty(changeType))
            q = q.Where(x => x.ChangeType == changeType);
        if (!string.IsNullOrEmpty(keyword))
            q = q.Where(x =>
                (x.ChangeCode != null && x.ChangeCode.Contains(keyword)) ||
                (x.ChangeName != null && x.ChangeName.Contains(keyword)) ||
                (x.ChangeDesc != null && x.ChangeDesc.Contains(keyword)) ||
                (x.ChangePerson != null && x.ChangePerson.Contains(keyword)) ||
                (x.DutyPerson != null && x.DutyPerson.Contains(keyword)));
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.CreateDate)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new { items, total, page, pageSize });
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<CHNG>> Get(int id)
    {
        var e = await _ctx.CHNG.FindAsync(id);
        return e == null ? ApiResponse<CHNG>.Fail("Not found", 404) : ApiResponse<CHNG>.Ok(e);
    }

    [HttpPost]
    public async Task<ApiResponse<CHNG>> Create([FromBody] CHNG e)
    {
        var userName = User.FindFirst("Account")?.Value ?? "";
        e.Creator = userName;
        e.CreateDate = DateTime.Now;

        // 自动生成变更单号
        if (string.IsNullOrEmpty(e.ChangeCode))
            e.ChangeCode = "ECR" + DateTime.Now.ToString("yyMMddHHmmss");

        // 默认值
        e.State ??= "PDM_STATE1";
        e.ChangeType ??= "PDM_CHANGE_TYPE1";
        e.ChangeCauseType ??= "PDM_CHANGECAUSE_TYPE1";
        e.ChangeLevel ??= "PDM_CHANGELEVEL_TYPE3";
        e.ChangePerson ??= userName;
        e.DutyPerson ??= userName;
        e.StartDate ??= DateTime.Today;
        e.EndDate ??= DateTime.Today.AddDays(7);
        e.IsComplete = false;

        _ctx.CHNG.Add(e);
        await _ctx.SaveChangesAsync();
        return ApiResponse<CHNG>.Ok(e);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<CHNG>> Update(int id, [FromBody] CHNG e)
    {
        var x = await _ctx.CHNG.FindAsync(id);
        if (x == null) return ApiResponse<CHNG>.Fail("Not found", 404);

        // 保留不可修改的字段
        var originalCreator = x.Creator;
        var originalCreateDate = x.CreateDate;
        var originalCode = x.ChangeCode;

        _ctx.Entry(x).CurrentValues.SetValues(e);
        x.Id = id;
        x.Creator = originalCreator;
        x.CreateDate = originalCreateDate;
        x.ChangeCode = originalCode;

        await _ctx.SaveChangesAsync();
        return ApiResponse<CHNG>.Ok(x);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var x = await _ctx.CHNG.FindAsync(id);
        if (x == null) return ApiResponse<bool>.Fail("变更单不存在", 404);

        // 已执行审批流程的不能删除
        if (!string.IsNullOrEmpty(x.FlowCode))
            return ApiResponse<bool>.Fail("当前变更单已执行审批流程，不能删除");

        // 只有 PDM_STATE1 状态才能删除
        if (x.State != "PDM_STATE1")
            return ApiResponse<bool>.Fail("当前变更单状态不允许删除");

        // 删除关联对象
        var objs = await _ctx.CHNGOBJ.Where(o => o.CHNGId == id).ToListAsync();
        _ctx.CHNGOBJ.RemoveRange(objs);

        // 删除附件
        var aths = await _ctx.PDMATH.Where(a => a.AthClass == "CHNG" && a.ObjectId == id).ToListAsync();
        _ctx.PDMATH.RemoveRange(aths);

        // 删除变更单
        _ctx.CHNG.Remove(x);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    // ====== 表配置（ACLN 驱动） ======

    [HttpGet("table-config")]
    [AllowAnonymous]
    public async Task<ApiResponse<object>> GetTableConfig()
    {
        // 自动导入缺失的列 Schema
        await ImportColumnsFromSchema("CHNG");

        var cols = await _ctx.ACLN
            .Where(a => a.tablename == "CHNG")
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
                    isvisable = true,
                    displayindex = idx,
                    colwidth = 100,
                    isfix = false,
                    isreadonly = c.COLUMN_NAME == "Id" || c.COLUMN_NAME == "Creator" || c.COLUMN_NAME == "CreateDate",
                    IsNotNull = c.COLUMN_NAME == "ChangeCode" || c.COLUMN_NAME == "ChangeName"
                });
                idx++;
            }
            await _ctx.SaveChangesAsync();
        }
        catch { /* 静默失败，不影响主流程 */ }
    }

    // ====== 审批流 ======

    [AllowAnonymous][HttpGet("{id}/flow")]
    public async Task<ApiResponse<object>> GetFlow(int id)
    {
        var chng = await _ctx.CHNG.FindAsync(id);
        if (chng == null || string.IsNullOrEmpty(chng.FlowCode))
            return ApiResponse<object>.Ok(new { flow = (object?)null, nodes = Array.Empty<object>() });

        if (!int.TryParse(chng.FlowCode, out var flowId))
            return ApiResponse<object>.Ok(new { flow = (object?)null, nodes = Array.Empty<object>() });

        var flow = await _ctx.AFLOW.FindAsync(flowId);
        var nodes = await _ctx.AFLOWN.Where(n => n.FlowId == flowId).OrderBy(n => n.FNodeNo).ToListAsync();
        return ApiResponse<object>.Ok(new { flow, nodes });
    }

    [AllowAnonymous][HttpGet("flow-templates")]
    public async Task<ApiResponse<object>> GetFlowTemplates([FromQuery] string? changeType = null)
    {
        var q = _ctx.AFLOW.Where(f => f.IsPublic && f.TempleteState != "PDM_STATE1");
        if (!string.IsNullOrEmpty(changeType))
            q = q.Where(f => f.FlowClass == "PDM_FLOWTEMP1" || f.FlowForm == changeType);
        var items = await q.OrderByDescending(f => f.Id).ToListAsync();
        return ApiResponse<object>.Ok(new { items });
    }

    [AllowAnonymous][HttpGet("signing-users")]
    public async Task<ApiResponse<object>> GetSigningUsers()
    {
        // 获取有签署权限的用户（存在 AUTHVAL 记录且 AuthCode 包含 CHK 的用户）
        var authCodes = await _ctx.AUTHVAL
            .Where(av => av.AuthCode != null && av.AuthCode.Contains("CHK"))
            .Select(av => av.Account)
            .Distinct()
            .ToListAsync();
        if (authCodes.Count == 0)
        {
            // 无权限记录时返回全部用户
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
        var chng = await _ctx.CHNG.FindAsync(id);
        if (chng == null) return ApiResponse<object>.Fail("变更单不存在", 404);
        if (!string.IsNullOrEmpty(chng.FlowCode)) return ApiResponse<object>.Fail("已存在审批流程");

        var template = await _ctx.AFLOW.FindAsync(dto.FlowTemplateId);
        if (template == null) return ApiResponse<object>.Fail("流程模板不存在", 404);

        var templateNodes = await _ctx.AFLOWN.Where(n => n.FlowId == dto.FlowTemplateId).OrderBy(n => n.FNodeNo).ToListAsync();
        if (templateNodes.Count == 0) return ApiResponse<object>.Fail("流程模板没有节点");

        var userName = User.FindFirst("Account")?.Value ?? "";
        var flowCode = "FL" + DateTime.Now.ToString("yyMMddHHmmss");

        var flow = new AFLOW
        {
            FlowName = "单据流程",
            FlowCode = flowCode,
            FlowDesc = $"单据：{chng.ChangeName}",
            IsTemplete = false,
            IsHaveObject = await _ctx.CHNGOBJ.AnyAsync(o => o.CHNGId == id),
            FlowState = "PDM_FLOWSTATE1",
            ObjectClass = "PDMCHG",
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
                Remark = chng.ChangeLevel
            });
        }

        // 更新变更单
        chng.FlowCode = flow.Id.ToString();
        chng.State = "PDM_STATE2";
        await _ctx.SaveChangesAsync();

        return ApiResponse<object>.Ok(new { flowId = flow.Id });
    }

    [HttpPost("{id}/submit-flow")]
    public async Task<ApiResponse<object>> SubmitFlow(int id)
    {
        var chng = await _ctx.CHNG.FindAsync(id);
        if (chng == null) return ApiResponse<object>.Fail("变更单不存在", 404);
        if (string.IsNullOrEmpty(chng.FlowCode) || !int.TryParse(chng.FlowCode, out var flowId))
            return ApiResponse<object>.Fail("未找到审批流程");

        var firstNode = await _ctx.AFLOWN.FirstOrDefaultAsync(n => n.FlowId == flowId && n.FNodeNo == 1);
        if (firstNode == null) return ApiResponse<object>.Fail("流程节点异常");
        if (firstNode.FNodeState != "PDM_FLOWNODESTATE1") return ApiResponse<object>.Fail("已发起过流程");

        var userName = User.FindFirst("Account")?.Value ?? "";
        firstNode.Checker = userName;
        firstNode.RealyChecker = userName;
        firstNode.CheckerResult = "发起";
        firstNode.CheckDate = DateTime.Now;
        firstNode.CheckerDesc = chng.ChangeName;
        firstNode.FNodeState = "PDM_FLOWNODESTATE2";

        chng.State = "PDM_STATE3";
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    [HttpPost("{id}/sign-node")]
    public async Task<ApiResponse<object>> SignNode(int id, [FromBody] SignNodeDto dto)
    {
        var chng = await _ctx.CHNG.FindAsync(id);
        if (chng == null) return ApiResponse<object>.Fail("变更单不存在", 404);
        if (string.IsNullOrEmpty(chng.FlowCode) || !int.TryParse(chng.FlowCode, out var flowId))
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
            chng.State = "PDM_STATE4";
            chng.IsComplete = true;
        }

        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { allDone });
    }

    [HttpPost("{id}/revoke-sign")]
    public async Task<ApiResponse<object>> RevokeSign(int id, [FromBody] SignNodeDto dto)
    {
        var chng = await _ctx.CHNG.FindAsync(id);
        if (chng == null) return ApiResponse<object>.Fail("变更单不存在", 404);
        if (string.IsNullOrEmpty(chng.FlowCode) || !int.TryParse(chng.FlowCode, out var flowId))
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
        chng.State = "PDM_STATE3";
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    [HttpPost("{id}/return-node")]
    public async Task<ApiResponse<object>> ReturnNode(int id, [FromBody] SignNodeDto dto)
    {
        var chng = await _ctx.CHNG.FindAsync(id);
        if (chng == null) return ApiResponse<object>.Fail("变更单不存在", 404);
        if (string.IsNullOrEmpty(chng.FlowCode) || !int.TryParse(chng.FlowCode, out var flowId))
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

        // 向前面的已签署节点的所有签署人发送通知
        var prevSigners = await _ctx.AFLOWN
            .Where(n => n.FlowId == flowId && n.FNodeNo < node.FNodeNo
                && n.FNodeState == "PDM_FLOWNODESTATE2"
                && !string.IsNullOrEmpty(n.RealyChecker))
            .Select(n => n.RealyChecker)
            .Distinct()
            .ToListAsync();

        foreach (var rcpt in prevSigners)
        {
            _ctx.AMSG.Add(new AMSG
            {
                MsgType = "通知",
                MsgFrom = userName,
                MsgToRange = rcpt,
                MsgTitle = $"流程退回通知",
                Msg = $"变更单「{chng.ChangeName}」的审批流程已被 {userName} 在节点「{node.FNodeName}」退回。\n退回原因：{dto.Desc ?? "无"}",
                MsgLevel = "重要",
                IsSend = true,
                SendDate = DateTime.Now,
                IsRead = false,
            });
        }

        // 更新流程状态为退回，清除变更单流程关联
        var flow = await _ctx.AFLOW.FindAsync(flowId);
        if (flow != null) flow.FlowState = "PDM_FLOWSTATE3";
        chng.State = "PDM_STATE3";
        chng.FlowCode = null;
        await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { });
    }

    [HttpPut("{id}/choose-checker")]
    public async Task<ApiResponse<object>> ChooseChecker(int id, [FromBody] ChooseCheckerDto dto)
    {
        var chng = await _ctx.CHNG.FindAsync(id);
        if (chng == null) return ApiResponse<object>.Fail("变更单不存在", 404);
        if (string.IsNullOrEmpty(chng.FlowCode) || !int.TryParse(chng.FlowCode, out var flowId))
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
        var chng = await _ctx.CHNG.FindAsync(id);
        if (chng == null) return ApiResponse<object>.Fail("变更单不存在", 404);
        if (string.IsNullOrEmpty(chng.FlowCode) || !int.TryParse(chng.FlowCode, out var flowId))
            return ApiResponse<object>.Fail("未找到审批流程");

        // 已执行的流程不能删除（第1个节点之后有已签的）
        var executed = await _ctx.AFLOWN.AnyAsync(n => n.FlowId == flowId && n.FNodeNo != 1 && n.FNodeState != "PDM_FLOWNODESTATE1");
        if (executed) return ApiResponse<object>.Fail("流程已执行，不能删除");

        var nodes = await _ctx.AFLOWN.Where(n => n.FlowId == flowId).ToListAsync();
        _ctx.AFLOWN.RemoveRange(nodes);

        var flow = await _ctx.AFLOW.FindAsync(flowId);
        if (flow != null) _ctx.AFLOW.Remove(flow);

        chng.FlowCode = null;
        chng.State = "PDM_STATE1";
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

    // ====== CHNGOBJVIEW 视图查询（LINQ 实时拼装，不依赖 MySQL 视图） ======

    [AllowAnonymous][HttpGet("{id}/objects-view")]
    public async Task<ApiResponse<object>> GetObjectsView(int id,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        // 查询 CHNGOBJ 数据
        var chngObjs = await _ctx.CHNGOBJ
            .Where(o => o.CHNGId == id)
            .OrderBy(o => o.Id)
            .ToListAsync();

        if (chngObjs.Count == 0)
            return ApiResponse<object>.Ok(new { items = Array.Empty<object>(), total = 0, page, pageSize });

        // 分别获取 PDMAT 和 PDDFL 关联数据
        var partIds = chngObjs.Where(o => o.ObjectClass == "PDMAT" && int.TryParse(o.ObjectId, out _))
            .Select(o => int.Parse(o.ObjectId!)).Distinct().ToList();
        var docIds = chngObjs.Where(o => o.ObjectClass == "PDDFL" && int.TryParse(o.ObjectId, out _))
            .Select(o => int.Parse(o.ObjectId!)).Distinct().ToList();

        var parts = partIds.Count > 0
            ? await _ctx.PDMAT.Where(m => partIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id)
            : new Dictionary<int, PDMAT>();
        var docs = docIds.Count > 0
            ? await _ctx.PDDFL.Where(d => docIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id)
            : new Dictionary<int, PDDFL>();

        // 获取版本状态
        var partVerIds = chngObjs.Where(o => o.ObjectClass == "PDMAT").Select(o => o.ObjectId).ToList();
        var docVerIds = chngObjs.Where(o => o.ObjectClass == "PDDFL").Select(o => o.ObjectId).ToList();

        var partVers = partVerIds.Count > 0
            ? await _ctx.PDMVE.Where(v => partVerIds.Contains(v.PDMATId.ToString())).ToListAsync()
            : new List<PDMVE>();
        var docVers = docVerIds.Count > 0
            ? await _ctx.PDDVE.Where(v => docVerIds.Contains(v.PDDFLId.ToString())).ToListAsync()
            : new List<PDDVE>();

        // 拼装视图结果
        var result = chngObjs.Select(obj =>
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
                obj.Id, obj.CHNGId, obj.ObjectClass, obj.ObjectId, obj.ObjectVer, obj.ObjectDirId,
                obj.ObjectChangeDesc, obj.ResultState, obj.Creator, obj.CreateDate, obj.Remark,
                ObjectCode = objectCode, ObjectName = objectName, ObjectType = objectType,
                ObjectDirCode = objectDirCode, Owner = owner, LastVersion = lastVersion,
                UpdateDate = updateDate, Updator = updator, CheckoutStatus = checkoutStatus,
                ObjectRemark = (obj.ObjectClass == "PDMAT" && int.TryParse(obj.ObjectId, out var pid) && parts.ContainsKey(pid))
                    ? parts[pid].Remark : (obj.ObjectClass == "PDDFL" && int.TryParse(obj.ObjectId, out var did) && docs.ContainsKey(did))
                    ? docs[did].Remark : null,
                State = state
            };
        }).ToList();

        var total = result.Count;
        var paged = result.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return ApiResponse<object>.Ok(new { items = paged, total, page, pageSize });
    }

    [AllowAnonymous][HttpGet("chngobjview-table-config")]
    public async Task<ApiResponse<object>> GetChngObjViewTableConfig()
    {
        await ImportViewColumnsFromSchema("CHNGOBJVIEW");
        var cols = await _ctx.ACLN
            .Where(a => a.tablename == "CHNGOBJVIEW")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID, a.columnname, a.chname, a.isvisable, a.displayindex, a.colwidth, a.isfix, a.isreadonly, a.RuleNo, a.RuleDisplay, a.ResultDisplay, a.IsNeed, a.IsNotNull, a.IsKey, a.IsHead, a.IsSum, a.IsChange, a.DefaultValue })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { columns = cols });
    }

    private async Task ImportViewColumnsFromSchema(string tableName)
    {
        try
        {
            int existingCount = await _ctx.ACLN.Where(a => a.tablename == tableName).CountAsync();
            if (existingCount > 0) return;

            // 视图无法从 INFORMATION_SCHEMA 读取列，从已有 ACLN 中同名字段复制中文名
            var viewColumns = new[] {
                "Id","CHNGId","ObjectClass","ObjectId","ObjectVer","ObjectDirId",
                "ObjectChangeDesc","ResultState","Creator","CreateDate","Remark",
                "ObjectCode","ObjectName","ObjectType","ObjectDirCode","Owner",
                "LastVersion","UpdateDate","Updator","CheckoutStatus","ObjectRemark","State"
            };

            int idx = 1;
            foreach (var colName in viewColumns)
            {
                // 从任意一张已有 ACLN 表中查找同名列的中文名
                var existing = await _ctx.ACLN
                    .Where(a => a.columnname == colName && !string.IsNullOrEmpty(a.chname))
                    .OrderBy(a => a.chname)
                    .FirstOrDefaultAsync();
                var chname = existing?.chname ?? colName;

                _ctx.ACLN.Add(new ACLN
                {
                    ID = $"{tableName} {colName}",
                    tablename = tableName,
                    columnname = colName,
                    chname = chname,
                    isvisable = colName != "CHNGId" && colName != "ObjectDirId" && colName != "ObjectDirCode"
                        && colName != "Owner" && colName != "LastVersion" && colName != "UpdateDate"
                        && colName != "Updator" && colName != "ObjectRemark",
                    displayindex = idx,
                    colwidth = colName.Contains("Desc") || colName.Contains("Name") || colName.Contains("Code") ? 140 : 100,
                    isfix = false,
                    isreadonly = colName == "Id" || colName == "CHNGId" || colName == "Creator" || colName == "CreateDate"
                });
                idx++;
            }
            await _ctx.SaveChangesAsync();
        }
        catch { /* 静默失败 */ }
    }

    // ====== CHNGOBJ 关联对象管理 ======

    [HttpGet("{id}/objects")]
    public async Task<ApiResponse<object>> GetObjects(int id)
    {
        var objs = await _ctx.CHNGOBJ.Where(o => o.CHNGId == id).OrderBy(o => o.Id).ToListAsync();
        return ApiResponse<object>.Ok(new { items = objs });
    }

    [HttpPost("{id}/objects")]
    public async Task<ApiResponse<CHNGOBJ>> AddObject(int id, [FromBody] CHNGOBJ obj)
    {
        var x = await _ctx.CHNG.FindAsync(id);
        if (x == null) return ApiResponse<CHNGOBJ>.Fail("变更单不存在", 404);

        var userName = User.FindFirst("Account")?.Value ?? "";
        obj.CHNGId = id;
        obj.Creator = userName;
        obj.CreateDate = DateTime.Now;

        _ctx.CHNGOBJ.Add(obj);
        await _ctx.SaveChangesAsync();
        return ApiResponse<CHNGOBJ>.Ok(obj);
    }

    [HttpPut("{id}/objects/{objId}")]
    public async Task<ApiResponse<CHNGOBJ>> UpdateObject(int id, int objId, [FromBody] CHNGOBJ e)
    {
        var obj = await _ctx.CHNGOBJ.FirstOrDefaultAsync(o => o.Id == objId && o.CHNGId == id);
        if (obj == null) return ApiResponse<CHNGOBJ>.Fail("关联对象不存在", 404);

        // 只更新前端传来的非只读字段（不覆盖未显示的字段）
        if (e.ObjectChangeDesc != null) obj.ObjectChangeDesc = e.ObjectChangeDesc;
        if (e.ResultState != null) obj.ResultState = e.ResultState;
        if (e.Remark != null) obj.Remark = e.Remark;
        await _ctx.SaveChangesAsync();
        return ApiResponse<CHNGOBJ>.Ok(obj);
    }

    [HttpDelete("{id}/objects/{objId}")]
    public async Task<ApiResponse<bool>> RemoveObject(int id, int objId)
    {
        var obj = await _ctx.CHNGOBJ.FirstOrDefaultAsync(o => o.Id == objId && o.CHNGId == id);
        if (obj == null) return ApiResponse<bool>.Fail("关联对象不存在", 404);

        _ctx.CHNGOBJ.Remove(obj);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    [HttpPost("{id}/collect-objects")]
    public async Task<ApiResponse<object>> CollectObjects(int id, [FromBody] List<CollectObjectDto> objects)
    {
        var chng = await _ctx.CHNG.FindAsync(id);
        if (chng == null) return ApiResponse<object>.Fail("变更单不存在", 404);
        var userName = User.FindFirst("Account")?.Value ?? "";

        var existing = await _ctx.CHNGOBJ.Where(o => o.CHNGId == id).ToListAsync();
        var existingKeys = new HashSet<string>(existing.Select(o => $"{o.ObjectClass}|{o.ObjectId}"));

        int added = 0;
        foreach (var obj in objects)
        {
            var key = $"{obj.ObjectClass}|{obj.ObjectId}";
            if (existingKeys.Contains(key)) continue;
            existingKeys.Add(key);
            _ctx.CHNGOBJ.Add(new CHNGOBJ
            {
                CHNGId = id, ObjectClass = obj.ObjectClass, ObjectId = obj.ObjectId,
                ObjectVer = obj.ObjectVersion ?? "A1.0", Creator = userName, CreateDate = DateTime.Now
            });
            added++;
        }
        if (added > 0) await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { added });
    }

    [HttpPost("{id}/collect-bom")]
    public async Task<ApiResponse<object>> CollectBom(int id, [FromBody] List<CollectObjectDto> objects)
    {
        var chng = await _ctx.CHNG.FindAsync(id);
        if (chng == null) return ApiResponse<object>.Fail("变更单不存在", 404);
        var userName = User.FindFirst("Account")?.Value ?? "";

        var existing = await _ctx.CHNGOBJ.Where(o => o.CHNGId == id).ToListAsync();
        var existingKeys = new HashSet<string>(existing.Select(o => $"{o.ObjectClass}|{o.ObjectId}"));

        var allCollected = new HashSet<string>();
        foreach (var obj in objects)
        {
            allCollected.Add($"{obj.ObjectClass}|{obj.ObjectId}");
            await CollectBomRecursive(obj.ObjectClass, obj.ObjectId, allCollected);
        }

        // 批量获取最新版本
        var versionMap = await GetLatestVersions(allCollected);

        int added = 0;
        foreach (var key in allCollected)
        {
            if (existingKeys.Contains(key)) continue;
            var parts = key.Split('|');
            if (parts.Length != 2) continue;
            _ctx.CHNGOBJ.Add(new CHNGOBJ
            {
                CHNGId = id, ObjectClass = parts[0], ObjectId = parts[1],
                ObjectVer = versionMap.GetValueOrDefault(key, "A1.0"),
                Creator = userName, CreateDate = DateTime.Now
            });
            added++;
        }
        if (added > 0) await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { added });
    }

    [HttpPost("{id}/collect-related")]
    public async Task<ApiResponse<object>> CollectRelated(int id, [FromBody] List<CollectObjectDto> objects)
    {
        var chng = await _ctx.CHNG.FindAsync(id);
        if (chng == null) return ApiResponse<object>.Fail("变更单不存在", 404);
        var userName = User.FindFirst("Account")?.Value ?? "";

        var existing = await _ctx.CHNGOBJ.Where(o => o.CHNGId == id).ToListAsync();
        var existingKeys = new HashSet<string>(existing.Select(o => $"{o.ObjectClass}|{o.ObjectId}"));

        var extra = new HashSet<string>();
        foreach (var obj in objects)
        {
            if (obj.ObjectClass == "PDDFL" && int.TryParse(obj.ObjectId, out var docId))
            {
                var items = await _ctx.PDPTD.Where(x => x.PDDFLId == docId).ToListAsync();
                foreach (var x in items) extra.Add($"PDMAT|{x.PDMATId}");
            }
            else if (obj.ObjectClass == "PDMAT" && int.TryParse(obj.ObjectId, out var partId))
            {
                var items = await _ctx.PDPTD.Where(x => x.PDMATId == partId).ToListAsync();
                foreach (var x in items) extra.Add($"PDDFL|{x.PDDFLId}");
            }
        }

        var allKeys = extra.ToHashSet();
        var versionMap = await GetLatestVersions(allKeys);

        int added = 0;
        foreach (var key in allKeys)
        {
            if (existingKeys.Contains(key)) continue;
            var parts = key.Split('|');
            if (parts.Length != 2) continue;
            _ctx.CHNGOBJ.Add(new CHNGOBJ
            {
                CHNGId = id, ObjectClass = parts[0], ObjectId = parts[1],
                ObjectVer = versionMap.GetValueOrDefault(key, "A1.0"),
                Creator = userName, CreateDate = DateTime.Now
            });
            added++;
        }
        if (added > 0) await _ctx.SaveChangesAsync();
        return ApiResponse<object>.Ok(new { added });
    }

    private async Task<Dictionary<string, string>> GetLatestVersions(HashSet<string> keys)
    {
        var result = new Dictionary<string, string>();
        var partIds = new List<int>();
        var docIds = new List<int>();
        foreach (var key in keys)
        {
            var parts = key.Split('|');
            if (parts.Length != 2) continue;
            if (parts[0] == "PDMAT" && int.TryParse(parts[1], out var pid)) partIds.Add(pid);
            if (parts[0] == "PDDFL" && int.TryParse(parts[1], out var did)) docIds.Add(did);
        }
        if (partIds.Count > 0)
        {
            var list = await _ctx.PDMAT.Where(m => partIds.Contains(m.Id)).Select(m => new { m.Id, m.LastVersion }).ToListAsync();
            foreach (var x in list)
                if (!string.IsNullOrEmpty(x.LastVersion))
                    result[$"PDMAT|{x.Id}"] = x.LastVersion;
        }
        if (docIds.Count > 0)
        {
            var list = await _ctx.PDDFL.Where(d => docIds.Contains(d.Id)).Select(d => new { d.Id, d.LastVersion }).ToListAsync();
            foreach (var x in list)
                if (!string.IsNullOrEmpty(x.LastVersion))
                    result[$"PDDFL|{x.Id}"] = x.LastVersion;
        }
        return result;
    }

    private async Task CollectBomRecursive(string objectClass, string objectId, HashSet<string> collected)
    {
        // 查 PDBOM 中此对象的直接子项
        var children = await _ctx.PDBOM
            .Where(x => x.ObjectClass == objectClass && x.ObjectId == objectId && (x.PId == null || x.PId == 0))
            .ToListAsync();
        foreach (var root in children)
        {
            await CollectBomDescendants(root.Id, collected);
        }
    }

    private async Task CollectBomDescendants(int parentBomId, HashSet<string> collected)
    {
        var children = await _ctx.PDBOM.Where(x => x.PId == parentBomId).ToListAsync();
        foreach (var child in children)
        {
            var key = $"{child.ObjectClass}|{child.ObjectId}";
            if (collected.Add(key))
            {
                await CollectBomDescendants(child.Id, collected);
            }
        }
    }

    public class CollectObjectDto
    {
        public string ObjectClass { get; set; } = "";
        public string ObjectId { get; set; } = "";
        public string? ObjectVersion { get; set; }
    }

    [AllowAnonymous][HttpGet("chngobj-table-config")]
    public async Task<ApiResponse<object>> GetChngObjTableConfig()
    {
        var cols = await _ctx.ACLN
            .Where(a => a.tablename == "CHNGOBJ")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID, a.columnname, a.chname, a.isvisable, a.displayindex, a.colwidth, a.isfix, a.isreadonly, a.IsNotNull, a.IsNeed, a.IsKey, a.DefaultValue })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { columns = cols });
    }

    private static string ToCamel(string? s) =>
        string.IsNullOrEmpty(s) ? "" : JsonNamingPolicy.CamelCase.ConvertName(s);
}
