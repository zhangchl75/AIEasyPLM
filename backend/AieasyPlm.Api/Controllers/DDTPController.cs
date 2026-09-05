using System.Text.Json;
using AieasyPlm.Domain.Entities;
using AieasyPlm.Repository;
using AieasyPlm.Service.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Api.Controllers;

[ApiController][Route("api/[controller]")][Authorize]
public class DDTPController : ControllerBase
{
    private readonly PlmDbContext _ctx;
    public DDTPController(PlmDbContext ctx) => _ctx = ctx;

    [HttpGet] public async Task<ApiResponse<object>> GetPaged([FromQuery] int page=1,[FromQuery] int pageSize=20,[FromQuery] string? keyword=null){
        var q=_ctx.DDTP.AsQueryable();
        if(!string.IsNullOrEmpty(keyword)) q=q.Where(x=>(x.FileTypeCodeName!=null&&x.FileTypeCodeName.Contains(keyword))||x.FileTypeCode.Contains(keyword)||(x.Suffix!=null&&x.Suffix.Contains(keyword)));
        var total=await q.CountAsync(); var items=await q.OrderBy(x=>x.FileTypeCode).Skip((page-1)*pageSize).Take(pageSize).ToListAsync();
        return ApiResponse<object>.Ok(new{items,total,page,pageSize});
    }
    [HttpGet("{id}")] public async Task<ApiResponse<DDTP>> Get(string id){var e=await _ctx.DDTP.FindAsync(id);return e==null?ApiResponse<DDTP>.Fail("Not found",404):ApiResponse<DDTP>.Ok(e);}
    [HttpPost] public async Task<ApiResponse<DDTP>> Create([FromBody]DDTP e){_ctx.DDTP.Add(e);await _ctx.SaveChangesAsync();return ApiResponse<DDTP>.Ok(e);}
    [HttpPut("{id}")] public async Task<ApiResponse<DDTP>> Update(string id,[FromBody]DDTP e){var x=await _ctx.DDTP.FindAsync(id);if(x==null)return ApiResponse<DDTP>.Fail("Not found",404);_ctx.Entry(x).CurrentValues.SetValues(e);x.FileTypeCode=id;await _ctx.SaveChangesAsync();return ApiResponse<DDTP>.Ok(x);}
    [HttpDelete("{id}")] public async Task<ApiResponse<bool>> Delete(string id){var x=await _ctx.DDTP.FindAsync(id);if(x==null)return ApiResponse<bool>.Fail("Not found",404);_ctx.DDTP.Remove(x);await _ctx.SaveChangesAsync();return ApiResponse<bool>.Ok(true);}

    [AllowAnonymous][HttpGet("table-config")]
    public async Task<ApiResponse<TableConfigDto>> GetTableConfig(){
        var cols=await _ctx.ACLN.Where(a=>a.tablename=="DDTP" && a.isvisable).OrderBy(a=>a.displayindex).ToListAsync();
        return ApiResponse<TableConfigDto>.Ok(new TableConfigDto{TableName="DDTP",Columns=cols.Select(c=>new ColumnConfigDto{ColumnName=ToCamel(c.columnname),ChName=c.chname??c.columnname??"",DisplayIndex=c.displayindex??0,IsVisable=c.isvisable,IsReadonly=c.isreadonly,IsNotNull=c.IsNotNull??false,ColWidth=c.colwidth>0?c.colwidth:120,IsFix=c.isfix}).ToList()});
    }
    [AllowAnonymous]
    [HttpGet("icon/{suffix}")]
    public async Task<IActionResult> GetIconBySuffix(string suffix)
    {
        if (string.IsNullOrEmpty(suffix)) return NotFound();
        var clean = suffix.TrimStart('.').ToLower();
        var ddtp = await _ctx.DDTP.FirstOrDefaultAsync(x =>
            x.Suffix == "." + clean || x.Suffix == clean || x.Suffix == "." + clean.ToUpper() || x.Suffix == clean.ToUpper());
        if (ddtp?.TypPic == null || ddtp.TypPic.Length == 0) return NotFound();
        // 通过文件头判断图片格式
        var contentType = "image/png";
        if (ddtp.TypPic.Length > 3)
        {
            if (ddtp.TypPic[0] == 0xFF && ddtp.TypPic[1] == 0xD8) contentType = "image/jpeg";
            else if (ddtp.TypPic[0] == 0x47 && ddtp.TypPic[1] == 0x49) contentType = "image/gif";
            else if (ddtp.TypPic[0] == 0x89 && ddtp.TypPic[1] == 0x50) contentType = "image/png";
            else if (ddtp.TypPic[0] == 0x42 && ddtp.TypPic[1] == 0x4D) contentType = "image/bmp";
        }
        return File(ddtp.TypPic, contentType);
    }

    private static string ToCamel(string? s)=>string.IsNullOrEmpty(s)?"":JsonNamingPolicy.CamelCase.ConvertName(s);
}
