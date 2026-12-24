using System.Text;
using System.Threading.RateLimiting;
using LeanPcos.Api.Data;
using LeanPcos.Api.Hubs;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Helper: converts Neon's postgres:// or postgresql:// URI into an Npgsql connection string automatically
static string NormalizePostgresConnectionString(string raw)
{
    if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
        !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        return raw;

    var uri = new Uri(raw);
    var userInfo = uri.UserInfo.Split(':', 2);
    var csb = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.Port > 0 ? uri.Port : 5432,
        Username = Uri.UnescapeDataString(userInfo[0]),
        Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "",
        Database = uri.AbsolutePath.TrimStart('/'),
        SslMode = SslMode.Require
    };
    return csb.ConnectionString;
}

// Database: SQLite for zero-setup local dev; Postgres (Neon) when Database__Provider=Postgres or DATABASE_URL is set
var neonUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
var dbProvider = builder.Configuration["Database:Provider"]
    ?? (!string.IsNullOrWhiteSpace(neonUrl) ? "Postgres" : "Sqlite");
var rawConnStr = !string.IsNullOrWhiteSpace(neonUrl)
    ? neonUrl
    : (builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=bloomcare.db");

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (dbProvider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
        options.UseNpgsql(NormalizePostgresConnectionString(rawConnStr));
    else
        options.UseSqlite(rawConnStr);
});

// Persistent Data Protection keys for encrypting BYOK Gemini API keys at rest
var keysDir = Environment.GetEnvironmentVariable("DATA_PROTECTION_KEYS_DIR")
    ?? Path.Combine(builder.Environment.ContentRootPath, "dataprotection-keys");
Directory.CreateDirectory(keysDir);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
    .SetApplicationName("BloomCare.LeanPcos");

// JWT Auth — strictly enforce a strong non-default secret outside Development
var jwtKey = builder.Configuration["Jwt:Key"];
const string legacyDevJwtLiteral = "LeanPcosSuperSecretLocalDevKey_ChangeInProd_2026!#";
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32 || jwtKey == legacyDevJwtLiteral)
{
    if (builder.Environment.IsDevelopment())
    {
        jwtKey = legacyDevJwtLiteral;
        builder.Configuration["Jwt:Key"] = jwtKey;
    }
    else
    {
        throw new InvalidOperationException("Jwt:Key (env var Jwt__Key) must be set to a strong random secret (>= 32 chars) outside Development.");
    }
}
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "LeanPcos.Api";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "LeanPcos.Web";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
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
        // Allow SignalR WebSockets to authenticate using ?access_token=<jwt>
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/chat"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddAuthorization();
builder.Services.AddSignalR();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 12,
                Window = TimeSpan.FromMinutes(5),
                QueueLimit = 0
            }));
    options.AddPolicy("invite", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? context.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 6,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0
            }));
});
builder.Services.AddHttpClient("gemini", client => client.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddHttpClient("cloudinary", client => client.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddHttpClient("email", client => client.Timeout = TimeSpan.FromSeconds(15));

// Storage provider: Local (dev) or Cloudinary (free zero-card prod)
var storageProvider = builder.Configuration["Storage:Provider"] ?? "Local";
if (storageProvider.Equals("Cloudinary", StringComparison.OrdinalIgnoreCase))
    builder.Services.AddScoped<IPhotoStorageService, CloudinaryPhotoStorageService>();
else
    builder.Services.AddScoped<IPhotoStorageService, LocalPhotoStorageService>();

// Domain Services
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserProvisioningService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<KeyProtectionService>();
builder.Services.AddScoped<NutritionEstimatorService>();
builder.Services.AddScoped<GeminiAnalysisService>();
builder.Services.AddScoped<DoctorReportPdfService>();
builder.Services.AddScoped<GamificationService>();
builder.Services.AddScoped<CycleIntelligenceService>();
builder.Services.AddScoped<ReminderService>();

// CORS: reads Cors:AllowedOrigins array OR comma-separated CORS_ALLOWED_ORIGINS env var
var envOrigins = Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS");
var allowedOrigins = !string.IsNullOrWhiteSpace(envOrigins)
    ? envOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    : (builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
        ?? ["http://localhost:5173", "http://127.0.0.1:5173"]);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AppCors", policy =>
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var seedDemo = app.Environment.IsDevelopment() || string.Equals(Environment.GetEnvironmentVariable("SEED_DEMO_USERS"), "true", StringComparison.OrdinalIgnoreCase);
    await SeedData.InitializeAsync(db, seedDemo);
}

// Serve local uploaded photos only when using Local storage
if (!storageProvider.Equals("Cloudinary", StringComparison.OrdinalIgnoreCase))
{
    var uploadsPath = Path.Combine(app.Environment.ContentRootPath, "uploads");
    Directory.CreateDirectory(uploadsPath);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(uploadsPath),
        RequestPath = "/uploads"
    });
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseForwardedHeaders();
app.UseCors("AppCors");
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    service = "BloomCare Lean PCOS API",
    phase = 3,
    db = dbProvider,
    storage = storageProvider,
    time = DateTime.UtcNow
}));
app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");

app.Run();
