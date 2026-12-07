using PcBuilder.Web.Components;
using PcBuilder.Core.Compatibility;
using PcBuilder.Core.Budget;
using PcBuilder.Core.Models;
using PcBuilder.Core.Performance;
using PcBuilder.Data.Catalog;
using PcBuilder.Web.Services;
using PcBuilder.Web.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography.X509Certificates;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddSingleton<CatalogLoader>();
builder.Services.AddSingleton<CatalogValidator>();
builder.Services.AddSingleton<CatalogStore>();
builder.Services.AddScoped<CatalogSearchState>();
builder.Services.AddScoped<BuildState>();
builder.Services.AddScoped<SessionStore>();
builder.Services.AddSingleton<PowerEstimator>();
builder.Services.AddSingleton<PerformanceScorer>();
builder.Services.AddSingleton<BottleneckAnalyzer>();
builder.Services.AddSingleton<ICompatibilityRule, CpuSocketRule>();
builder.Services.AddSingleton<ICompatibilityRule, MemoryTypeRule>();
builder.Services.AddSingleton<ICompatibilityRule, MemoryCapacityRule>();
builder.Services.AddSingleton<ICompatibilityRule, MotherboardFormFactorRule>();
builder.Services.AddSingleton<ICompatibilityRule, GpuClearanceRule>();
builder.Services.AddSingleton<ICompatibilityRule, CoolerClearanceRule>();
builder.Services.AddSingleton<ICompatibilityRule, CoolerSocketRule>();
builder.Services.AddSingleton<ICompatibilityRule, StorageCompatibilityRule>();
builder.Services.AddSingleton<ICompatibilityRule, PsuCapacityRule>();
builder.Services.AddSingleton<ICompatibilityRule, GpuPowerConnectorRule>();
builder.Services.AddSingleton<ICompatibilityRule, IntegratedGraphicsRule>();
builder.Services.AddSingleton<CompatibilityEngine>();
builder.Services.AddSingleton<BudgetPlanner>();
builder.Services.AddHostedService<CatalogInitializationService>();

var dataProtectionConnectionString = builder.Configuration.GetConnectionString("DataProtection");
if (!string.IsNullOrWhiteSpace(dataProtectionConnectionString))
{
    dataProtectionConnectionString = NpgsqlConnectionString.Normalize(dataProtectionConnectionString);
}
var dataProtectionCertificate = builder.Configuration["DataProtection:CertificatePfxBase64"];
var dataProtectionCertificatePassword = builder.Configuration["DataProtection:CertificatePassword"];
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("PCBuilderPH");

if (!string.IsNullOrWhiteSpace(dataProtectionCertificate))
{
    var certificate = X509CertificateLoader.LoadPkcs12(
        Convert.FromBase64String(dataProtectionCertificate),
        dataProtectionCertificatePassword,
        X509KeyStorageFlags.EphemeralKeySet);
    dataProtection.ProtectKeysWithCertificate(certificate);
}

if (!string.IsNullOrWhiteSpace(dataProtectionConnectionString))
{
    builder.Services.AddDbContext<DataProtectionKeyContext>(options =>
        options.UseNpgsql(dataProtectionConnectionString));
    dataProtection.PersistKeysToDbContext<DataProtectionKeyContext>();
}

var app = builder.Build();

if (string.IsNullOrWhiteSpace(dataProtectionConnectionString))
{
    app.Logger.LogWarning(
        "Persistent Data Protection storage is not configured. Set ConnectionStrings:DataProtection to retain keys across container restarts.");
}
else if (string.IsNullOrWhiteSpace(dataProtectionCertificate))
{
    app.Logger.LogWarning(
        "Data Protection keys are persisted without application-level encryption. Set DataProtection:CertificatePfxBase64 and DataProtection:CertificatePassword to encrypt them before storage.");
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
// Serve physical published assets as a fallback for hosts that don't resolve
// framework static-asset endpoints consistently (including Render's container).
app.UseStaticFiles();
app.UseAntiforgery();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/data-check") && !app.Environment.IsDevelopment())
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await next();
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
