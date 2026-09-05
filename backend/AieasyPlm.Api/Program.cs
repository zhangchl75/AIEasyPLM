using System.Text;
using AieasyPlm.Repository;
using AieasyPlm.Infrastructure.Auth;
using AieasyPlm.Repository.Implements;
using AieasyPlm.Repository.Interfaces;
using AieasyPlm.Service.Implements;
using AieasyPlm.Service.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// 注册 GBK 等编码支持（读取 SolidWorks 生成的 ANSI 编码文件）
System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

// Load connection string from separate file (gitignored, contains password)
builder.Configuration.AddJsonFile("dbconfig.json", optional: true, reloadOnChange: true);

// ================== Database ==================
// PostgreSQL: 库中日期列为 timestamp without time zone，启用 legacy 行为使 DateTime 直接映射（无 UTC Kind 限制）
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
builder.Host.UseWindowsService();
builder.Services.AddDbContext<PlmDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")
    ));

// ================== AutoMapper ==================
builder.Services.AddAutoMapper(typeof(AieasyPlm.Service.Mapper.AutoMapperProfile));

// ================== JWT ==================
builder.Services.AddSingleton<JwtHelper>();
var jwtKey = Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"] ?? "AieasyPlmDefaultJwtKey2024!@#$%^&*()");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "AieasyPlm",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "AieasyPlm",
            IssuerSigningKey = new SymmetricSecurityKey(jwtKey)
        };
    });

// ================== DI - Repository ==================
builder.Services.AddScoped<IAUSRRepository, AUSRRepository>();
builder.Services.AddScoped<IACLNRepository, ACLNRepository>();
builder.Services.AddScoped<IADICRepository, ADICRepository>();
builder.Services.AddScoped<IADICSRepository, ADICSRepository>();

// ================== DI - Service ==================
builder.Services.AddScoped<IAUSRService, AUSRService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IADICService, ADICService>();
builder.Services.AddScoped<IADICSService, ADICSService>();

// ================== DI - MinIO ==================
builder.Services.AddScoped<AieasyPlm.Domain.Interfaces.IMinioService, AieasyPlm.Infrastructure.Storage.MinioService>();

// ================== DI - HttpClient (for AiController) ==================
builder.Services.AddHttpClient<AieasyPlm.Api.Controllers.AiController>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(120);
});

// ================== Controllers ==================
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // 兼容前端日期组件 yyyy-MM-dd HH:mm:ss 空格分隔格式
        options.JsonSerializerOptions.Converters.Add(
            new AieasyPlm.Api.Converters.DateTimeJsonConverter());
    });

// ================== Swagger ==================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "AIEasyPLM API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header. Example: \"Bearer {token}\"",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// ================== CORS ==================
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowVue", policy =>
    {
        policy.SetIsOriginAllowed(origin =>
        {
            // 允许 localhost、127.0.0.1 及内网 IP（支持 SolidWorks 客户端从其他机器访问）
            if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
            {
                if (uri.Host == "localhost" || uri.Host == "127.0.0.1") return true;
                // 允许内网 IP: 10.x, 172.16-31.x, 192.168.x
                if (uri.Host.StartsWith("10.") || uri.Host.StartsWith("192.168.")) return true;
                if (uri.Host.StartsWith("172."))
                {
                    var parts = uri.Host.Split('.');
                    if (parts.Length >= 2 && int.TryParse(parts[1], out var seg))
                        return seg >= 16 && seg <= 31;
                }
            }
            return false;
        })
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials();
    });
});

var app = builder.Build();

// ================== Middleware Pipeline ==================
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowVue");

// 全局异常中间件：让 500 返回具体错误信息而非空白页
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (Exception ex)
    {
        ctx.Response.StatusCode = 500;
        ctx.Response.ContentType = "application/json";
        var inner = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
        var detail = new { code = 500, message = inner, stack = ex.StackTrace?.Split('\n').Take(5) };
        await ctx.Response.WriteAsJsonAsync(detail);
    }
});

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
