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

// Load connection string from separate file (gitignored, contains password)
builder.Configuration.AddJsonFile("dbconfig.json", optional: true, reloadOnChange: true);

// ================== Database ==================
builder.Services.AddDbContext<PlmDbContext>(options =>
    options.UseMySql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        ServerVersion.AutoDetect(builder.Configuration.GetConnectionString("DefaultConnection"))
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

// ================== DI - Service ==================
builder.Services.AddScoped<IAUSRService, AUSRService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IADICService, ADICService>();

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
            var uri = new Uri(origin);
            return uri.Host == "localhost" || uri.Host == "127.0.0.1";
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
