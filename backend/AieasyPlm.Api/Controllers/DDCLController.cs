using System.Text.Json;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class DDCLController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public DDCLController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet] public async Task<ApiResponse<object>> GetPaged([FromQuery] int page=1,[FromQuery] int pageSize=20,[FromQuery] string? keyword=null){
        var q=_ctx.DDCL.AsQueryable();
        if(!string.IsNullOrEmpty(keyword)) q=q.Where(x=>(x.FileClassName!=null&&x.FileClassName.Contains(keyword))||x.FileClassCode.Contains(keyword));
        var total=await q.CountAsync(); var items=await q.OrderBy(x=>x.FileClassCode).Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }
    [HttpGet("{id}")] public async Task<ApiResponse<DDCL>> Get(string id){var e=await _ctx.DDCL.FindAsync(id);return e==null?ApiResponse<DDCL>.Fail("Not found",404):ApiResponse<DDCL>.Ok(e);}
    [HttpPost] public async Task<ApiResponse<DDCL>> Create([FromBody]DDCL e){_ctx.DDCL.Add(e);await _ctx.SaveChangesAsync();return ApiResponse<DDCL>.Ok(e);}
    [HttpPut("{id}")] public async Task<ApiResponse<DDCL>> Update(string id,[FromBody]DDCL e){var x=await _ctx.DDCL.FindAsync(id);if(x==null)return ApiResponse<DDCL>.Fail("Not found",404);_ctx.Entry(x).CurrentValues.SetValues(e);x.FileClassCode=id;await _ctx.SaveChangesAsync();return ApiResponse<DDCL>.Ok(x);}
    [HttpDelete("{id}")] public async Task<ApiResponse<bool>> Delete(string id){var x=await _ctx.DDCL.FindAsync(id);if(x==null)return ApiResponse<bool>.Fail("Not found",404);_ctx.DDCL.Remove(x);await _ctx.SaveChangesAsync();return ApiResponse<bool>.Ok(true);}

    [AllowAnonymous][HttpGet("table-config")]
    public async Task<ApiResponse<TableConfigDto>> GetTableConfig(){
        var cols=await _ctx.ACLN.Where(a=>a.tablename=="DDCL" && a.isvisable).OrderBy(a=>a.displayindex).ToListAsync();
        return ApiResponse<TableConfigDto>.Ok(new TableConfigDto{TableName="DDCL",Columns=cols.Select(c=>new ColumnConfigDto{ColumnName=ToCamel(c.columnname),ChName=c.chname??c.columnname??"",DisplayIndex=c.displayindex??0,IsVisable=c.isvisable,IsReadonly=c.isreadonly,IsNotNull=c.IsNotNull??false,ColWidth=c.colwidth>0?c.colwidth:120,IsFix=c.isfix}).ToList()});
    }
    private static string ToCamel(string? s)=>string.IsNullOrEmpty(s)?"":JsonNamingPolicy.CamelCase.ConvertName(s);
}
