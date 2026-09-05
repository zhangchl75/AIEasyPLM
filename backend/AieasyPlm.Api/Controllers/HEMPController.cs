using System.Text.Json;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class HEMPController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public HEMPController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet] public async Task<ApiResponse<object>> GetPaged([FromQuery] int page=1,[FromQuery] int pageSize=20,[FromQuery] string? keyword=null,[FromQuery] string? depNo=null){
        var q=_ctx.HEMP.AsQueryable();
        if(!string.IsNullOrEmpty(keyword)) q=q.Where(x=>(x.EmpName!=null&&x.EmpName.Contains(keyword))||x.EmpNo.Contains(keyword)||(x.EnName!=null&&x.EnName.Contains(keyword)));
        if(!string.IsNullOrEmpty(depNo)) q=q.Where(x=>x.DepNo==depNo);
        var total=await q.CountAsync(); var items=await q.OrderBy(x=>x.EmpNo).Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }
    [HttpGet("{id}")] public async Task<ApiResponse<HEMP>> Get(string id){var e=await _ctx.HEMP.FindAsync(id);return e==null?ApiResponse<HEMP>.Fail("Not found",404):ApiResponse<HEMP>.Ok(e);}
    [HttpPost] public async Task<ApiResponse<HEMP>> Create([FromBody]HEMP e){_ctx.HEMP.Add(e);await _ctx.SaveChangesAsync();return ApiResponse<HEMP>.Ok(e);}
    [HttpPut("{id}")] public async Task<ApiResponse<HEMP>> Update(string id,[FromBody]HEMP e){var x=await _ctx.HEMP.FindAsync(id);if(x==null)return ApiResponse<HEMP>.Fail("Not found",404);_ctx.Entry(x).CurrentValues.SetValues(e);x.EmpNo=id;await _ctx.SaveChangesAsync();return ApiResponse<HEMP>.Ok(x);}
    [HttpDelete("{id}")] public async Task<ApiResponse<bool>> Delete(string id){var x=await _ctx.HEMP.FindAsync(id);if(x==null)return ApiResponse<bool>.Fail("Not found",404);_ctx.HEMP.Remove(x);await _ctx.SaveChangesAsync();return ApiResponse<bool>.Ok(true);}

    [AllowAnonymous][HttpGet("table-config")]
    public async Task<ApiResponse<TableConfigDto>> GetTableConfig(){
        var cols=await _ctx.ACLN.Where(a=>a.tablename=="HEMP" && a.isvisable).OrderBy(a=>a.displayindex).ToListAsync();
        return ApiResponse<TableConfigDto>.Ok(new TableConfigDto{TableName="HEMP",Columns=cols.Select(c=>new ColumnConfigDto{ColumnName=ToCamel(c.columnname),ChName=c.chname??c.columnname??"",DisplayIndex=c.displayindex??0,IsVisable=c.isvisable,IsReadonly=c.isreadonly,IsNotNull=c.IsNotNull??false,ColWidth=c.colwidth>0?c.colwidth:120,IsFix=c.isfix,RuleDisplay=c.RuleDisplay}).ToList()});
    }
    private static string ToCamel(string? s)=>string.IsNullOrEmpty(s)?"":JsonNamingPolicy.CamelCase.ConvertName(s);
}
