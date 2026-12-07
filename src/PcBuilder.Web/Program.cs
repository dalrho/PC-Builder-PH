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
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Antiforgery;
using PcBuilder.Data.Auth;
using PcBuilder.Data.Builds;

if (args.Length > 0 && args[0].Equals("--import-catalog", StringComparison.OrdinalIgnoreCase))
{
    return await CatalogImportCommand.RunAsync(args.Skip(1).ToArray());
}

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = ".PcBuilderPH.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(1);
        options.SlidingExpiration = false;
        options.LoginPath = "/account";
    });
builder.Services.AddAuthorization();
builder.Services.AddSingleton<CatalogLoader>();
builder.Services.AddSingleton<CatalogValidator>();
builder.Services.AddSingleton<CatalogStore>();
var supabaseUrl = builder.Configuration["Supabase:Url"];
var supabasePublishableKey = builder.Configuration["Supabase:PublishableKey"] ?? builder.Configuration["Supabase:AnonKey"];
builder.Services.AddHttpClient("SupabaseCatalog");
builder.Services.AddSingleton(sp => new SupabaseCatalogReader(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("SupabaseCatalog"),
    supabaseUrl,
    supabasePublishableKey));
builder.Services.AddHttpClient("SupabaseAuth");
builder.Services.AddSingleton(sp => new SupabaseAuthClient(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("SupabaseAuth"),
    supabaseUrl,
    supabasePublishableKey));
builder.Services.AddHttpClient("SupabaseBuilds");
builder.Services.AddSingleton(sp => new SupabaseBuildClient(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("SupabaseBuilds"),
    supabaseUrl,
    supabasePublishableKey));
builder.Services.AddScoped<CatalogSearchState>();
builder.Services.AddScoped<BuildState>();
builder.Services.AddScoped<SessionStore>();
builder.Services.AddScoped<SavedBuildRepository>();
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
app.UseAuthentication();
app.UseAuthorization();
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

app.MapPost("/auth/sign-in", async (HttpContext context, SupabaseAuthClient auth) =>
{
    try
    {
        await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
    }
    catch (AntiforgeryValidationException)
    {
        return Results.LocalRedirect("/account?error=security");
    }

    var form = await context.Request.ReadFormAsync(context.RequestAborted);
    var email = form["email"].ToString().Trim();
    var password = form["password"].ToString();
    if (email.Length == 0 || password.Length == 0)
    {
        return Results.LocalRedirect("/account?error=credentials");
    }

    try
    {
        var session = await auth.SignInAsync(email, password, context.RequestAborted);
        await SignInCookieAsync(context, session);
        return Results.LocalRedirect("/");
    }
    catch (SupabaseAuthException)
    {
        return Results.LocalRedirect("/account?error=credentials");
    }
    catch (HttpRequestException)
    {
        return Results.LocalRedirect("/account?error=unavailable");
    }
    catch (InvalidOperationException)
    {
        return Results.LocalRedirect("/account?error=configuration");
    }
});

app.MapPost("/auth/sign-up", async (HttpContext context, SupabaseAuthClient auth) =>
{
    try
    {
        await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
    }
    catch (AntiforgeryValidationException)
    {
        return Results.LocalRedirect("/account?error=security");
    }

    var form = await context.Request.ReadFormAsync(context.RequestAborted);
    var email = form["email"].ToString().Trim();
    var password = form["password"].ToString();
    if (email.Length == 0 || password.Length < 8)
    {
        return Results.LocalRedirect("/account?error=signup-input");
    }

    try
    {
        var session = await auth.SignUpAsync(email, password, context.RequestAborted);
        if (session is null)
        {
            return Results.LocalRedirect("/account?message=confirm-email");
        }

        await SignInCookieAsync(context, session);
        return Results.LocalRedirect("/");
    }
    catch (SupabaseAuthException exception)
    {
        return Results.LocalRedirect($"/account?error={Uri.EscapeDataString(exception.ErrorCode)}");
    }
    catch (HttpRequestException)
    {
        return Results.LocalRedirect("/account?error=unavailable");
    }
    catch (InvalidOperationException)
    {
        return Results.LocalRedirect("/account?error=configuration");
    }
});

app.MapPost("/auth/sign-out", async (HttpContext context, SupabaseAuthClient auth) =>
{
    try
    {
        await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
    }
    catch (AntiforgeryValidationException)
    {
        return Results.LocalRedirect("/");
    }

    var accessToken = context.User.FindFirstValue("supabase_access_token");
    if (!string.IsNullOrWhiteSpace(accessToken))
    {
        try
        {
            await auth.SignOutAsync(accessToken, context.RequestAborted);
        }
        catch (Exception exception) when (exception is HttpRequestException or SupabaseAuthException or InvalidOperationException)
        {
            // Clear the local cookie even when Supabase is temporarily unavailable.
        }
    }

    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("/account?message=signed-out");
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
return 0;

static async Task SignInCookieAsync(HttpContext context, PasswordAuthResult session)
{
    var expiresAt = DateTimeOffset.UtcNow.AddSeconds(session.ExpiresInSeconds);
    var identity = new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, session.UserId),
        new Claim(ClaimTypes.Email, session.Email),
        new Claim("supabase_access_token", session.AccessToken),
        new Claim("supabase_expires_at", expiresAt.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture))
    ],
    CookieAuthenticationDefaults.AuthenticationScheme);

    await context.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity),
        new AuthenticationProperties { IsPersistent = false, ExpiresUtc = expiresAt });
}
