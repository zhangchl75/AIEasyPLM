using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PDBOMViewPDMATController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDBOMViewPDMATController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet("tree")]
    public async Task<ApiResponse<object>> GetTree(
        [FromQuery] string objectId,[FromQuery] string objectClass,
        [FromQuery] string? objectVersion=null)
    {
        var q = _ctx.PDBOMViewForPDMAT
            .Where(x => x.ObjectId == objectId && x.ObjectClass == objectClass
                && (x.PId == null || x.PId == 0));
        if(!string.IsNullOrEmpty(objectVersion))
            q = q.Where(x => x.ObjectVersion == objectVersion);
        var roots = await q.OrderBy(x => x.Id).ToListAsync();
        List<PDBOMViewForPDMAT> all = new(roots);
        foreach(var r in roots) await LoadChildren(r.Id, all);
        var tree = BuildTree(all);
        return ApiResponse<object>.Ok(new{ items = tree });
    }

    [HttpGet("table-config")][AllowAnonymous]
    public async Task<ApiResponse<object>> GetTableConfig()
    {
        await ImportColumnsFromSchema("pdbomviewforpdmat");
        var cols = await _ctx.ACLN.Where(a => a.tablename == "pdbomviewforpdmat")
            .OrderBy(a => a.displayindex)
            .Select(a => new { a.ID,a.columnname,a.chname,a.isvisable,a.displayindex,a.colwidth,a.isfix,a.isreadonly })
            .ToListAsync();
        return ApiResponse<object>.Ok(new{ columns = cols });
    }

    private async Task LoadChildren(int pid, List<PDBOMViewForPDMAT> all)
    {
        var children = await _ctx.PDBOMViewForPDMAT.Where(x => x.PId == pid).OrderBy(x => x.Id).ToListAsync();
        foreach(var c in children) { all.Add(c); await LoadChildren(c.Id, all); }
    }

    private static List<object> BuildTree(List<PDBOMViewForPDMAT> all)
    {
        var map = all.ToDictionary(x => x.Id, x => new Dictionary<string, object?>{
            ["id"]=x.Id,["pId"]=x.PId,["objectId"]=x.ObjectId,["objectClass"]=x.ObjectClass,
            ["objectVersion"]=x.ObjectVersion,["quantity"]=x.Quantity,
            ["relativePath"]=x.RelativePath,["remark"]=x.Remark,
            ["createDate"]=x.CreateDate,["creator"]=x.Creator,
            ["iCode"]=x.ICode,["iName"]=x.IName,["iType"]=x.IType,
            ["owner"]=x.Owner,["lastVersion"]=x.LastVersion,["checkoutStatus"]=x.CheckoutStatus,
            ["state"]=x.State,["unitCode"]=x.UnitCode,["getType"]=x.GetType,
            ["qulityCode"]=x.QulityCode,["gw"]=x.GW,["nw"]=x.NW,["thumbnailId"]=x.ThumbnailId,
            ["objectName"]=x.IName??x.ICode,["objectCode"]=x.ICode,
            ["children"]=new List<object>()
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

    private async Task ImportColumnsFromSchema(string tableName)
    {
        var existingIds = new HashSet<string>(await _ctx.ACLN.Where(a => a.tablename == tableName).Select(a => a.ID).ToListAsync());
        int maxIdx = await _ctx.ACLN.Where(a => a.tablename == tableName).MaxAsync(a => (int?)a.displayindex) ?? 0;
        var conn = _ctx.Database.GetDbConnection();
        if(conn.State == ConnectionState.Open) await conn.CloseAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COLUMN_NAME,DATA_TYPE,COLUMN_COMMENT FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA='AIPLM' AND TABLE_NAME=@t ORDER BY ORDINAL_POSITION";
        var p = cmd.CreateParameter(); p.ParameterName = "@t"; p.Value = tableName; cmd.Parameters.Add(p);
        if(conn.State != ConnectionState.Open) await conn.OpenAsync();
        using var setNames = conn.CreateCommand(); setNames.CommandText = "SET NAMES utf8mb4"; await setNames.ExecuteNonQueryAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        int idx = maxIdx + 1, added = 0;
        while(await reader.ReadAsync())
        {
            var colName = reader.GetString(0);
            var id = $"{tableName} {colName}";
            if(existingIds.Contains(id)) continue;
            var dataType = reader.GetString(1);
            var comment = reader.IsDBNull(2) ? "" : reader.GetString(2);
            _ctx.ACLN.Add(new ACLN{ ID=id,tablename=tableName,columnname=colName,chname=string.IsNullOrEmpty(comment)?colName:comment,
                displayindex=idx,isvisable=true,isfix=false,isreadonly=colName.Equals("Id",StringComparison.OrdinalIgnoreCase),
                colwidth=dataType.Contains("text")||dataType.Contains("varchar")?200:120,RuleDisplay=false,RuleNo=null,IsNeed=false,IsKey=false });
            idx++; added++;
        }
        reader.Close(); if(added > 0) await _ctx.SaveChangesAsync();
    }
}
