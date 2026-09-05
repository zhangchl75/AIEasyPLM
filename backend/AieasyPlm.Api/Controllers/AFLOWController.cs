using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Security.Claims;

namespace AieasyPlm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AFLOWController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public AFLOWController(PlmDbContext ctx) => _ctx = ctx;

    private string CurrentUser => User.FindFirst(ClaimTypes.Name)?.Value ?? "system";

    #region AFLOW CRUD

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null)
    {
        var q = _ctx.AFLOW.AsQueryable();
        if (!string.IsNullOrEmpty(keyword))
            q = q.Where(x => (x.FlowCode != null && x.FlowCode.Contains(keyword))
                || (x.FlowName != null && x.FlowName.Contains(keyword)));
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();
        return ApiResponse<object>.Ok(new { items, total, page, pageSize });
    }

    [HttpGet("{id}")]
    public async Task<ApiResponse<AFLOW>> GetById(int id)
    {
        var entity = await _ctx.AFLOW.FindAsync(id);
        if (entity == null) return ApiResponse<AFLOW>.Fail("流程模板不存在");
        return ApiResponse<AFLOW>.Ok(entity);
    }

    [HttpPost]
    public async Task<ApiResponse<AFLOW>> Create([FromBody] AFLOW dto)
    {
        if (string.IsNullOrWhiteSpace(dto.FlowName))
            return ApiResponse<AFLOW>.Fail("流程名称不能为空");

        dto.Id = 0;
        dto.FlowCode ??= "F" + DateTime.Now.ToString("yyyyMMddHHmmss");
        dto.FlowClass ??= "PDM_FLOWTEMP1";
        dto.TempleteState = "PDM_STATE1";
        dto.IsPublic = false;
        dto.IsTemplete = true;
        dto.IsHaveObject = false;
        dto.Creator = CurrentUser;
        dto.CreateDate = DateTime.Now;

        _ctx.AFLOW.Add(dto);
        await _ctx.SaveChangesAsync();
        return ApiResponse<AFLOW>.Ok(dto);
    }

    [HttpPut("{id}")]
    public async Task<ApiResponse<AFLOW>> Update(int id, [FromBody] AFLOW dto)
    {
        var entity = await _ctx.AFLOW.FindAsync(id);
        if (entity == null) return ApiResponse<AFLOW>.Fail("流程模板不存在");
        if (entity.TempleteState != "PDM_STATE1")
            return ApiResponse<AFLOW>.Fail("已发布的流程模板不可编辑");

        entity.FlowName = dto.FlowName ?? entity.FlowName;
        entity.FlowDesc = dto.FlowDesc ?? entity.FlowDesc;
        entity.FlowClass = dto.FlowClass ?? entity.FlowClass;
        entity.FlowForm = dto.FlowForm ?? entity.FlowForm;
        entity.Remark = dto.Remark ?? entity.Remark;
        entity.Updator = CurrentUser;
        entity.UpdateDate = DateTime.Now;

        await _ctx.SaveChangesAsync();
        return ApiResponse<AFLOW>.Ok(entity);
    }

    [HttpDelete("{id}")]
    public async Task<ApiResponse<bool>> Delete(int id)
    {
        var entity = await _ctx.AFLOW.FindAsync(id);
        if (entity == null) return ApiResponse<bool>.Fail("流程模板不存在");
        if (entity.TempleteState != "PDM_STATE1")
            return ApiResponse<bool>.Fail("已发布的流程模板不可删除");

        var hasNodes = await _ctx.AFLOWN.AnyAsync(n => n.FlowId == id);
        if (hasNodes)
            return ApiResponse<bool>.Fail("流程模板存在子节点，请先删除节点");

        _ctx.AFLOW.Remove(entity);
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    [HttpGet("table-config")]
    [AllowAnonymous]
    public async Task<ApiResponse<object>> GetTableConfig()
    {
        await ImportColumnsFromSchema("aflow");

        var cols = await _ctx.ACLN
            .Where(a => a.tablename == "AFLOW")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID, a.columnname, a.chname, a.isvisable, a.displayindex, a.colwidth, a.isfix, a.isreadonly, a.RuleNo, a.RuleDisplay, a.ResultDisplay, a.IsNeed, a.IsNotNull, a.IsKey, a.IsHead, a.IsSum, a.IsChange })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { columns = cols });
    }

    [HttpGet("node-table-config")]
    [AllowAnonymous]
    public async Task<ApiResponse<object>> GetNodeTableConfig()
    {
        await ImportColumnsFromSchema("aflown");

        var cols = await _ctx.ACLN
            .Where(a => a.tablename == "AFLOWN")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID, a.columnname, a.chname, a.isvisable, a.displayindex, a.colwidth, a.isfix, a.isreadonly, a.RuleNo, a.RuleDisplay, a.ResultDisplay, a.IsNeed, a.IsNotNull, a.IsKey, a.IsHead, a.IsSum, a.IsChange })
            .ToListAsync();
        return ApiResponse<object>.Ok(new { columns = cols });
    }

    #endregion

    #region AFLOWN 节点管理

    [HttpGet("{flowId}/nodes")]
    public async Task<ApiResponse<List<AFLOWN>>> GetNodes(int flowId)
    {
        var nodes = await _ctx.AFLOWN
            .Where(n => n.FlowId == flowId)
            .OrderBy(n => n.FNodeNo)
            .ToListAsync();
        return ApiResponse<List<AFLOWN>>.Ok(nodes);
    }

    [HttpPost("{flowId}/nodes")]
    public async Task<ApiResponse<AFLOWN>> CreateNode(int flowId, [FromBody] AFLOWN dto)
    {
        var flow = await _ctx.AFLOW.FindAsync(flowId);
        if (flow == null) return ApiResponse<AFLOWN>.Fail("流程模板不存在");
        if (flow.TempleteState != "PDM_STATE1")
            return ApiResponse<AFLOWN>.Fail("已发布的流程模板不可编辑");

        var maxNo = await _ctx.AFLOWN
            .Where(n => n.FlowId == flowId)
            .MaxAsync(n => (int?)n.FNodeNo) ?? 0;

        dto.Id = 0;
        dto.FlowId = flowId;
        dto.FNodeNo = maxNo + 1;
        dto.FNodeState = "0";
        dto.Creator = CurrentUser;
        dto.CreateDate = DateTime.Now;

        _ctx.AFLOWN.Add(dto);
        await _ctx.SaveChangesAsync();
        await UpdateFlowDesc(flowId);
        return ApiResponse<AFLOWN>.Ok(dto);
    }

    [HttpPut("{flowId}/nodes/{nodeId}")]
    public async Task<ApiResponse<AFLOWN>> UpdateNode(int flowId, int nodeId, [FromBody] AFLOWN dto)
    {
        var flow = await _ctx.AFLOW.FindAsync(flowId);
        if (flow == null) return ApiResponse<AFLOWN>.Fail("流程模板不存在");
        if (flow.TempleteState != "PDM_STATE1")
            return ApiResponse<AFLOWN>.Fail("已发布的流程模板不可编辑");

        var node = await _ctx.AFLOWN.FirstOrDefaultAsync(n => n.Id == nodeId && n.FlowId == flowId);
        if (node == null) return ApiResponse<AFLOWN>.Fail("节点不存在");

        node.FNodeName = dto.FNodeName ?? node.FNodeName;
        node.FNodeState = dto.FNodeState ?? node.FNodeState;
        node.Checker = dto.Checker ?? node.Checker;
        node.CheckRole = dto.CheckRole ?? node.CheckRole;
        node.IsCanSelect = dto.IsCanSelect;
        node.HaveTask = dto.HaveTask;
        node.FNodeEvent = dto.FNodeEvent ?? node.FNodeEvent;
        node.FNodeTask = dto.FNodeTask ?? node.FNodeTask;
        node.Remark = dto.Remark ?? node.Remark;

        await _ctx.SaveChangesAsync();
        await UpdateFlowDesc(flowId);
        return ApiResponse<AFLOWN>.Ok(node);
    }

    [HttpDelete("{flowId}/nodes/{nodeId}")]
    public async Task<ApiResponse<bool>> DeleteNode(int flowId, int nodeId)
    {
        var flow = await _ctx.AFLOW.FindAsync(flowId);
        if (flow == null) return ApiResponse<bool>.Fail("流程模板不存在");
        if (flow.TempleteState != "PDM_STATE1")
            return ApiResponse<bool>.Fail("已发布的流程模板不可编辑");

        var node = await _ctx.AFLOWN.FirstOrDefaultAsync(n => n.Id == nodeId && n.FlowId == flowId);
        if (node == null) return ApiResponse<bool>.Fail("节点不存在");

        _ctx.AFLOWN.Remove(node);
        await _ctx.SaveChangesAsync();

        // 重新编号
        var nodes = await _ctx.AFLOWN.Where(n => n.FlowId == flowId).OrderBy(n => n.FNodeNo).ToListAsync();
        for (int i = 0; i < nodes.Count; i++)
            nodes[i].FNodeNo = i + 1;
        await _ctx.SaveChangesAsync();
        await UpdateFlowDesc(flowId);

        return ApiResponse<bool>.Ok(true);
    }

    [HttpPut("{flowId}/nodes/reorder")]
    public async Task<ApiResponse<bool>> ReorderNodes(int flowId, [FromBody] List<int> nodeIds)
    {
        var flow = await _ctx.AFLOW.FindAsync(flowId);
        if (flow == null) return ApiResponse<bool>.Fail("流程模板不存在");
        if (flow.TempleteState != "PDM_STATE1")
            return ApiResponse<bool>.Fail("已发布的流程模板不可编辑");

        var nodes = await _ctx.AFLOWN.Where(n => n.FlowId == flowId).ToListAsync();
        for (int i = 0; i < nodeIds.Count; i++)
        {
            var node = nodes.FirstOrDefault(n => n.Id == nodeIds[i]);
            if (node != null)
                node.FNodeNo = i + 1;
        }
        await _ctx.SaveChangesAsync();
        await UpdateFlowDesc(flowId);
        return ApiResponse<bool>.Ok(true);
    }

    #endregion

    private async Task UpdateFlowDesc(int flowId)
    {
        var nodeNames = await _ctx.AFLOWN
            .Where(n => n.FlowId == flowId)
            .OrderBy(n => n.FNodeNo)
            .Select(n => n.FNodeName)
            .ToListAsync();
        var desc = string.Join("》", nodeNames.Where(n => !string.IsNullOrEmpty(n)));
        var flow = await _ctx.AFLOW.FindAsync(flowId);
        if (flow != null)
        {
            flow.FlowDesc = desc;
            await _ctx.SaveChangesAsync();
        }
    }

    #region 发布/取消发布

    [HttpPut("{id}/publish")]
    public async Task<ApiResponse<bool>> Publish(int id, [FromBody] PublishDto dto)
    {
        var flow = await _ctx.AFLOW.FindAsync(id);
        if (flow == null) return ApiResponse<bool>.Fail("流程模板不存在");

        if (dto.IsPublic)
        {
            var hasNodes = await _ctx.AFLOWN.AnyAsync(n => n.FlowId == id);
            if (!hasNodes)
                return ApiResponse<bool>.Fail("流程模板没有节点，无法发布");
            flow.IsPublic = true;
            flow.TempleteState = "PDM_STATE5";
        }
        else
        {
            flow.IsPublic = false;
            flow.TempleteState = "PDM_STATE1";
        }
        flow.Updator = CurrentUser;
        flow.UpdateDate = DateTime.Now;
        await _ctx.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true);
    }

    public class PublishDto
    {
        public bool IsPublic { get; set; }
    }

    #endregion

    #region 我的审批

    [HttpGet("my-approvals")]
    public async Task<ApiResponse<object>> GetMyApprovals()
    {
        var currentUser = User.FindFirst(ClaimTypes.Name)?.Value
                       ?? User.FindFirst("Account")?.Value
                       ?? "";

        if (string.IsNullOrEmpty(currentUser))
            return ApiResponse<object>.Fail("未登录");

        // 获取所有流程实例（非模板）及其节点
        var flows = await _ctx.AFLOW
            .Where(f => !f.IsTemplete)
            .ToListAsync();

        if (flows.Count == 0)
            return ApiResponse<object>.Ok(new { currentUser, needSign = Array.Empty<object>(), willSign = Array.Empty<object>() });

        var flowIds = flows.Select(f => f.Id).ToList();
        var allNodes = await _ctx.AFLOWN
            .Where(n => flowIds.Contains(n.FlowId ?? 0))
            .OrderBy(n => n.FlowId).ThenBy(n => n.FNodeNo)
            .ToListAsync();

        // 收集关联的变更单
        var chngIds = flows
            .Where(f => f.ObjectClass == "PDMCHG" && int.TryParse(f.ObjectId, out _))
            .Select(f => int.Parse(f.ObjectId!)).Distinct().ToList();
        var chngDict = chngIds.Count > 0
            ? (await _ctx.CHNG.Where(c => chngIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id))
            : new Dictionary<int, CHNG>();

        var needSign = new List<object>();
        var willSign = new List<object>();

        // 辅助函数：判断节点签署人是否为当前用户
        bool IsMe(AFLOWN n) =>
            n.Checker == currentUser ||
            n.RealyChecker == currentUser ||
            (!string.IsNullOrEmpty(n.CheckRole) && n.CheckRole == currentUser);

        foreach (var flow in flows)
        {
            var nodes = allNodes.Where(n => n.FlowId == flow.Id).ToList();
            if (nodes.Count == 0) continue;

            // 此流程中当前用户参与的所有待签署节点
            var myPendingNodes = nodes
                .Where(n => n.FNodeState == "PDM_FLOWNODESTATE1" && IsMe(n))
                .ToList();

            if (myPendingNodes.Count == 0) continue;

            // 找到全局第一个待签署节点
            var firstPending = nodes.First(n => n.FNodeState == "PDM_FLOWNODESTATE1");

            // 变更单信息
            string? changeCode = null, changeName = null;
            if (flow.ObjectClass == "PDMCHG" && int.TryParse(flow.ObjectId, out var cid) && chngDict.TryGetValue(cid, out var chng))
            { changeCode = chng.ChangeCode; changeName = chng.ChangeName; }

            // 遍历用户在此流程中的所有待签署节点，逐个归类
            foreach (var node in myPendingNodes)
            {
                var item = new
                {
                    flowId = flow.Id,
                    flowName = flow.FlowName,
                    flowCode = flow.FlowCode,
                    flowDesc = flow.FlowDesc,
                    flowState = flow.FlowState,
                    objectClass = flow.ObjectClass,
                    objectId = flow.ObjectId,
                    changeCode,
                    changeName,
                    currentNodeNo = node.FNodeNo,
                    currentNodeName = node.FNodeName,
                };

                if (node.FNodeNo == firstPending.FNodeNo)
                    needSign.Add(item);
                else
                    willSign.Add(item);
            }
        }

        return ApiResponse<object>.Ok(new { currentUser, needSign, willSign });
    }

    #endregion

    #region 列同步

    private async Task ImportColumnsFromSchema(string tableName)
    {
        try
        {
            var aclnTableName = tableName.ToUpper();
            int existingCount = await _ctx.ACLN.Where(a => a.tablename == aclnTableName).CountAsync();
            if (existingCount > 0) return;

            var sql = $"SELECT c.column_name AS \"COLUMN_NAME\", c.data_type AS \"DATA_TYPE\", col_description((c.table_schema||'.'||c.table_name)::regclass, c.ordinal_position) AS \"COLUMN_COMMENT\" FROM information_schema.columns c WHERE c.table_schema='public' AND c.table_name=LOWER('{tableName}') ORDER BY c.ordinal_position";
            var cols = await _ctx.Database.SqlQueryRaw<ColumnSchema>(sql).ToListAsync();

            int idx = 1;
            foreach (var c in cols)
            {
                _ctx.ACLN.Add(new ACLN
                {
                    ID = $"{aclnTableName} {c.COLUMN_NAME}",
                    tablename = aclnTableName,
                    columnname = c.COLUMN_NAME,
                    chname = string.IsNullOrEmpty(c.COLUMN_COMMENT) ? c.COLUMN_NAME : c.COLUMN_COMMENT,
                    displayindex = idx,
                    isvisable = true,
                    isfix = false,
                    isreadonly = c.COLUMN_NAME.Equals("Id", StringComparison.OrdinalIgnoreCase),
                    colwidth = c.DATA_TYPE.Contains("text") || c.DATA_TYPE.Contains("varchar") ? 200 : 120,
                    RuleDisplay = false, ResultDisplay = false,
                    IsNeed = false, IsNotNull = false,
                    IsKey = false, IsHead = false, IsSum = false, IsChange = false,
                });
                idx++;
            }
            if (cols.Count > 0) await _ctx.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ACLN] 自动补列失败 {tableName}: {ex.Message}");
        }
    }

    private class ColumnSchema
    {
        public string COLUMN_NAME { get; set; } = "";
        public string DATA_TYPE { get; set; } = "";
        public string? COLUMN_COMMENT { get; set; }
    }

    #endregion
}
