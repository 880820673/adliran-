using System.Text;
using System.Text.Json.Serialization;
using AdlIran.Api.BackgroundServices;
using AdlIran.Api.Endpoints;
using AdlIran.Api.Middleware;
using AdlIran.Application;
using AdlIran.Domain;
using AdlIran.Infrastructure;
using AdlIran.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

var webRoot = builder.Environment.WebRootPath ?? Path.Combine(builder.Environment.ContentRootPath, "wwwroot");
var uploadsRoot = Path.Combine(webRoot, "uploads");
var privateRoot = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "verifications");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, uploadsRoot, privateRoot);
builder.Services.AddHostedService<RequestExpiryWorker>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Client", policy => policy
        .WithOrigins("http://localhost:4200", "http://127.0.0.1:4200")
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var jwtKey = builder.Configuration["Jwt:Key"] ?? "AdlIran-Super-Secret-Key-For-Demo-2026-Change-Me!";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "AdlIran";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "AdlIranClient";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Admin", policy => policy.RequireRole(nameof(UserRole.Admin)));
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "AdlIran API",
        Version = "v1",
        Description = "سامانه ارسال لایحه، اظهارنامه، دادخواست و شکوائیه به دفاتر قضایی"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "توکن JWT را وارد کنید"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

app.UseMiddleware<AppExceptionMiddleware>();

app.Services.InitializeDatabase();
Directory.CreateDirectory(uploadsRoot);
Directory.CreateDirectory(privateRoot);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "AdlIran API v1");
        options.DocumentTitle = "AdlIran API";
    });
}

app.UseCors("Client");
var staticFileOptions = new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        var cacheControl = IsHashedAsset(context.File.Name)
            ? "public,max-age=31536000,immutable"
            : "no-cache";
        context.Context.Response.Headers.CacheControl = cacheControl;
    }
};

app.UseDefaultFiles();
app.UseStaticFiles(staticFileOptions);
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", service = "AdlIran API", time = DateTime.UtcNow }))
    .WithTags("Health");

app.MapGet("/api/health/db", async (AppDbContext db, IConfiguration configuration) =>
{
    var provider = configuration["Database:Provider"] ?? "SqlServer";
    try
    {
        if (!await db.Database.CanConnectAsync())
        {
            return Results.Json(new { status = "error", provider }, statusCode: 503);
        }

        return Results.Ok(new
        {
            status = "ok",
            provider,
            counts = new
            {
                users = await db.Users.CountAsync(),
                requests = await db.Requests.CountAsync(),
                tickets = await db.OfficeTickets.CountAsync(),
                contacts = await db.Contacts.CountAsync(),
                attachments = await db.Attachments.CountAsync()
            }
        });
    }
    catch (Exception exception)
    {
        return Results.Json(
            new { status = "error", provider, message = exception.GetType().Name },
            statusCode: 503);
    }
}).WithTags("Health");

app.MapAuthEndpoints();
app.MapLookupEndpoints();
app.MapDashboardEndpoints();
app.MapContactEndpoints();
app.MapRequestEndpoints();
app.MapCartableEndpoints();
app.MapOfficeEndpoints();
app.MapUploadEndpoints();
app.MapAdminEndpoints();
app.MapBaleEndpoints();
app.MapVerificationEndpoints();
app.MapUserEndpoints();
app.MapAdvisorEndpoints();
app.MapWalletEndpoints();

app.MapFallbackToFile("index.html", staticFileOptions);

app.Run();

// نام فایل‌های تولیدی Angular یک هش ۸ کاراکتری دارند؛ همان‌ها را می‌توان برای همیشه کش کرد.
static bool IsHashedAsset(string fileName)
{
    var dot = fileName.LastIndexOf('.');
    if (dot < 0)
    {
        return false;
    }

    var extension = fileName[dot..];
    if (!extension.Equals(".js", StringComparison.OrdinalIgnoreCase) &&
        !extension.Equals(".css", StringComparison.OrdinalIgnoreCase))
    {
        return false;
    }

    var dash = fileName.LastIndexOf('-', dot);
    return dash > 0 && dot - dash - 1 == 8;
}
