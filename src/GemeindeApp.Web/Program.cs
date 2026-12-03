using System.Globalization;
using System.Security.Claims;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using GemeindeApp.Infrastructure.Services;
using GemeindeApp.Web.Components;
using GemeindeApp.Web.Endpoints;
using GemeindeApp.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var germanCulture = CultureInfo.GetCultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentCulture = germanCulture;
CultureInfo.DefaultThreadCurrentUICulture = germanCulture;

var builder = WebApplication.CreateBuilder(args);

var appDataDir = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(appDataDir);
var keysDir = Path.Combine(appDataDir, "DataProtection-Keys");
Directory.CreateDirectory(keysDir);

builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
    .SetApplicationName("GemeindeApp");

var rawConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=App_Data/gemeinde.db";
var sqliteBuilder = new SqliteConnectionStringBuilder(rawConnectionString)
{
    DefaultTimeout = 10,
    ForeignKeys = true
};
if (!string.IsNullOrWhiteSpace(sqliteBuilder.DataSource)
    && sqliteBuilder.DataSource != ":memory:"
    && !Path.IsPathRooted(sqliteBuilder.DataSource))
{
    sqliteBuilder.DataSource = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, sqliteBuilder.DataSource));
}
if (Path.GetDirectoryName(sqliteBuilder.DataSource) is { Length: > 0 } dbDir)
{
    Directory.CreateDirectory(dbDir);
}
var connectionString = sqliteBuilder.ToString();

builder.Services.AddDbContext<ApplicationDbContext>(
    options => options.UseSqlite(connectionString),
    contextLifetime: ServiceLifetime.Scoped,
    optionsLifetime: ServiceLifetime.Singleton);

builder.Services.AddDbContextFactory<ApplicationDbContext>(
    options => options.UseSqlite(connectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.SignIn.RequireConfirmedAccount = true;
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireDigit = true;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/konto/login";
    options.AccessDeniedPath = "/konto/zugriff-verweigert";
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.Events.OnValidatePrincipal = async context =>
    {
        var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var signInManager = context.HttpContext.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();

        var user = string.IsNullOrEmpty(userId) ? null : await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            var email = context.Principal?.FindFirstValue(ClaimTypes.Email) ?? context.Principal?.Identity?.Name;
            if (!string.IsNullOrWhiteSpace(email))
            {
                user = await userManager.FindByEmailAsync(email.Trim());
            }

            if (user is not null && user.IsActive)
            {
                var freshPrincipal = await signInManager.CreateUserPrincipalAsync(user);
                context.ReplacePrincipal(freshPrincipal);
                context.ShouldRenew = true;
                return;
            }

            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }

        if (!user.IsActive)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        }
    };
});

var authBuilder = builder.Services.AddAuthentication();

var googleId = builder.Configuration["Authentication:Google:ClientId"];
var googleSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (OAuthProviderStatusService.HasValidCredentials(googleId, googleSecret))
{
    authBuilder.AddGoogle(options =>
    {
        options.ClientId = googleId!;
        options.ClientSecret = googleSecret!;
    });
}

var msId = builder.Configuration["Authentication:Microsoft:ClientId"];
var msSecret = builder.Configuration["Authentication:Microsoft:ClientSecret"];
if (OAuthProviderStatusService.HasValidCredentials(msId, msSecret))
{
    authBuilder.AddMicrosoftAccount(options =>
    {
        options.ClientId = msId!;
        options.ClientSecret = msSecret!;
    });
}

var fbId = builder.Configuration["Authentication:Facebook:AppId"];
var fbSecret = builder.Configuration["Authentication:Facebook:AppSecret"];
if (OAuthProviderStatusService.HasValidCredentials(fbId, fbSecret))
{
    authBuilder.AddFacebook(options =>
    {
        options.AppId = fbId!;
        options.AppSecret = fbSecret!;
    });
}

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthorization();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        options.DetailedErrors = builder.Environment.IsDevelopment();
    })
    .AddHubOptions(options =>
    {
        options.MaximumReceiveMessageSize = 512 * 1024;
    });

builder.Services.AddSingleton(new BackupStoragePaths(appDataDir, sqliteBuilder.DataSource));
builder.Services.AddSingleton<ParishLiveNotifier>();
builder.Services.AddSingleton<OAuthProviderStatusService>();
builder.Services.AddScoped<UserContextService>();
builder.Services.AddScoped<EmailNotificationService>();
builder.Services.AddScoped<InvitationService>();
builder.Services.AddScoped<GroupService>();
builder.Services.AddScoped<WorshipServiceManager>();
builder.Services.AddScoped<CalendarQueryService>();
builder.Services.AddScoped<WikiService>();
builder.Services.AddScoped<CouncilService>();
builder.Services.AddScoped<ChatService>();
builder.Services.AddScoped<CmsService>();
builder.Services.AddScoped<TicketService>();
builder.Services.AddScoped<BackupService>();
builder.Services.AddScoped<OnboardingService>();
builder.Services.AddScoped<OnboardingUiState>();

var app = builder.Build();

await DbSeeder.SeedAsync(
    app.Services,
    app.Environment.ContentRootPath,
    allowDemoAccounts: true);

app.UseForwardedHeaders();

var localizationOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(germanCulture),
    SupportedCultures = [germanCulture],
    SupportedUICultures = [germanCulture]
};
localizationOptions.RequestCultureProviders.Clear();
app.UseRequestLocalization(localizationOptions);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapAuthAndCalendarEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
