using System.Text.Json;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class PDCNTController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public PDCNTController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet]
    public async Task<ApiResponse<object>> GetPaged([FromQuery] int page=1,[FromQuery] int pageSize=20,[FromQuery] string? keyword=null)
    {
        var q = _ctx.PDCNT.AsQueryable();
        if(!string.IsNullOrEmpty(keyword)) q=q.Where(x=>(x.EXEName!=null&&x.EXEName.Contains(keyword))||(x.FileType!=null&&x.FileType.Contains(keyword))||(x.FileAttrName!=null&&x.FileAttrName.Contains(keyword)));
        var total=await q.CountAsync();
        var items=await q.OrderBy(x=>x.EXEName).ThenBy(x=>x.FileType).ThenBy(x=>x.LinesNo).Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }

    [HttpGet("{id}")] public async Task<ApiResponse<PDCNT>> Get(int id){var e=await _ctx.PDCNT.FindAsync(id);return e==null?ApiResponse<PDCNT>.Fail("Not found",404):ApiResponse<PDCNT>.Ok(e);}
    [HttpPost] public async Task<ApiResponse<PDCNT>> Create([FromBody]PDCNT e){_ctx.PDCNT.Add(e);await _ctx.SaveChangesAsync();return ApiResponse<PDCNT>.Ok(e);}
    [HttpPut("{id}")] public async Task<ApiResponse<PDCNT>> Update(int id,[FromBody]PDCNT e){var x=await _ctx.PDCNT.FindAsync(id);if(x==null)return ApiResponse<PDCNT>.Fail("Not found",404);_ctx.Entry(x).CurrentValues.SetValues(e);x.Id=id;await _ctx.SaveChangesAsync();return ApiResponse<PDCNT>.Ok(x);}
    [HttpDelete("{id}")] public async Task<ApiResponse<bool>> Delete(int id){var x=await _ctx.PDCNT.FindAsync(id);if(x==null)return ApiResponse<bool>.Fail("Not found",404);_ctx.PDCNT.Remove(x);await _ctx.SaveChangesAsync();return ApiResponse<bool>.Ok(true);}

    [AllowAnonymous][HttpGet("table-config")]
    public async Task<ApiResponse<TableConfigDto>> GetTableConfig(){
        var cols=await _ctx.ACLN.Where(a=>a.tablename=="PDCNT" && a.isvisable).OrderBy(a=>a.displayindex).ToListAsync();
        return ApiResponse<TableConfigDto>.Ok(new TableConfigDto{TableName="PDCNT",Columns=cols.Select(c=>new ColumnConfigDto{ColumnName=ToCamel(c.columnname),ChName=c.chname??c.columnname??"",DisplayIndex=c.displayindex??0,IsVisable=c.isvisable,IsReadonly=c.isreadonly,IsNotNull=c.IsNotNull??false,ColWidth=c.colwidth>0?c.colwidth:120,IsFix=c.isfix}).ToList()});
    }
    private static string ToCamel(string? s)=>string.IsNullOrEmpty(s)?"":JsonNamingPolicy.CamelCase.ConvertName(s);
}
