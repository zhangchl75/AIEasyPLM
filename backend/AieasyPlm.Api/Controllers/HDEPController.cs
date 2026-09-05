using System.Text.Json;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class HDEPController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public HDEPController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet] public async Task<ApiResponse<object>> GetPaged([FromQuery] int page=1,[FromQuery] int pageSize=100,[FromQuery] string? keyword=null){
        var q=_ctx.HDEP.AsQueryable();
        if(!string.IsNullOrEmpty(keyword)) q=q.Where(x=>(x.DepName!=null&&x.DepName.Contains(keyword))||x.DepNo.Contains(keyword));
        var total=await q.CountAsync(); var items=await q.OrderBy(x=>x.PNo).ThenBy(x=>x.DepNo).Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }
    [HttpGet("{id}")] public async Task<ApiResponse<HDEP>> Get(string id){var e=await _ctx.HDEP.FindAsync(id);return e==null?ApiResponse<HDEP>.Fail("Not found",404):ApiResponse<HDEP>.Ok(e);}
    [HttpPost] public async Task<ApiResponse<HDEP>> Create([FromBody]HDEP e){_ctx.HDEP.Add(e);await _ctx.SaveChangesAsync();return ApiResponse<HDEP>.Ok(e);}
    [HttpPut("{id}")] public async Task<ApiResponse<HDEP>> Update(string id,[FromBody]HDEP e){var x=await _ctx.HDEP.FindAsync(id);if(x==null)return ApiResponse<HDEP>.Fail("Not found",404);_ctx.Entry(x).CurrentValues.SetValues(e);x.DepNo=id;await _ctx.SaveChangesAsync();return ApiResponse<HDEP>.Ok(x);}
    [HttpDelete("{id}")] public async Task<ApiResponse<bool>> Delete(string id){
        var hasChildren=await _ctx.HDEP.AnyAsync(x=>x.PNo==id);
        if(hasChildren) return ApiResponse<bool>.Fail("该部门存在子部门，无法删除");
        var x=await _ctx.HDEP.FindAsync(id);if(x==null)return ApiResponse<bool>.Fail("Not found",404);_ctx.HDEP.Remove(x);await _ctx.SaveChangesAsync();return ApiResponse<bool>.Ok(true);
    }

    [AllowAnonymous][HttpGet("table-config")]
    public async Task<ApiResponse<TableConfigDto>> GetTableConfig(){
        var cols=await _ctx.ACLN.Where(a=>a.tablename=="HDEP" && a.isvisable).OrderBy(a=>a.displayindex).ToListAsync();
        return ApiResponse<TableConfigDto>.Ok(new TableConfigDto{TableName="HDEP",Columns=cols.Select(c=>new ColumnConfigDto{ColumnName=ToCamel(c.columnname),ChName=c.chname??c.columnname??"",DisplayIndex=c.displayindex??0,IsVisable=c.isvisable,IsReadonly=c.isreadonly,IsNotNull=c.IsNotNull??false,ColWidth=c.colwidth>0?c.colwidth:120,IsFix=c.isfix}).ToList()});
    }
    private static string ToCamel(string? s)=>string.IsNullOrEmpty(s)?"":JsonNamingPolicy.CamelCase.ConvertName(s);
}
