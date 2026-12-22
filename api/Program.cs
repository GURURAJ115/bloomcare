using System.Text;
using LeanPcos.Api.Data;
using LeanPcos.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Database: SQLite for zero-setup local dev; swap "Provider": "Postgres" for Neon in Phase 3
var dbProvider = builder.Configuration["Database:Provider"] ?? "Sqlite";
var connStr = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=bloomcare.db";

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (dbProvider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
        options.UseNpgsql(connStr);
    else
        options.UseSqlite(connStr);
});

// Persistent Data Protection keys for encrypting BYOK Gemini API keys at rest
var keysDir = Path.Combine(builder.Environment.ContentRootPath, "dataprotection-keys");
Directory.CreateDirectory(keysDir);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
    .SetApplicationName("BloomCare.LeanPcos");

// JWT Auth
var jwtKey = builder.Configuration["Jwt:Key"] ?? "LeanPcosSuperSecretLocalDevKey_ChangeInProd_2026!#";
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
    });

builder.Services.AddAuthorization();
builder.Services.AddHttpClient("gemini", client => client.Timeout = TimeSpan.FromSeconds(30));

// Domain Services
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserProvisioningService>();
builder.Services.AddScoped<KeyProtectionService>();
builder.Services.AddScoped<IPhotoStorageService, LocalPhotoStorageService>();
builder.Services.AddScoped<NutritionEstimatorService>();
builder.Services.AddScoped<GeminiAnalysisService>();
builder.Services.AddScoped<DoctorReportPdfService>();
builder.Services.AddScoped<GamificationService>();
builder.Services.AddScoped<CycleIntelligenceService>();
builder.Services.AddScoped<ReminderService>();

// CORS for Vite dev server & future PWA origins
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://127.0.0.1:5173"];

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
    await SeedData.InitializeAsync(db);
}

var uploadsPath = Path.Combine(app.Environment.ContentRootPath, "uploads");
Directory.CreateDirectory(uploadsPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads"
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AppCors");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", service = "BloomCare Lean PCOS API", phase = 2, time = DateTime.UtcNow }));
app.MapControllers();

app.Run();
