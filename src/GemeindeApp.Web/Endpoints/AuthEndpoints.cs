using System.Security.Claims;
using System.Text;
using GemeindeApp.Core.Authorization;
using GemeindeApp.Core.Calendar;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Services;
using GemeindeApp.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Web.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthAndCalendarEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/login", async (
            HttpContext httpContext,
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager) =>
        {
            var form = await httpContext.Request.ReadFormAsync();
            var email = form["email"].ToString().Trim();
            var password = form["password"].ToString();
            var rememberMe = form["rememberMe"].ToString() is "true" or "on";
            var returnUrl = form["returnUrl"].ToString();

            var safeReturnUrl = IsLocalUrl(returnUrl) ? returnUrl : "/portal";

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                return Results.Redirect($"/konto/login?error=missing&returnUrl={Uri.EscapeDataString(safeReturnUrl)}");
            }

            var user = await userManager.FindByEmailAsync(email);
            if (user is not null)
            {
                if (!user.IsActive)
                {
                    return Results.Redirect($"/konto/login?error=inactive&email={Uri.EscapeDataString(email)}");
                }

                if (!await userManager.IsEmailConfirmedAsync(user))
                {
                    return Results.Redirect($"/konto/login?error=unconfirmed&email={Uri.EscapeDataString(email)}");
                }
            }

            var result = await signInManager.PasswordSignInAsync(email, password, rememberMe, lockoutOnFailure: true);
            if (result.Succeeded)
            {
                return Results.LocalRedirect(safeReturnUrl);
            }

            if (result.IsLockedOut)
            {
                return Results.Redirect($"/konto/login?error=locked&email={Uri.EscapeDataString(email)}");
            }

            return Results.Redirect($"/konto/login?error=invalid&email={Uri.EscapeDataString(email)}&returnUrl={Uri.EscapeDataString(safeReturnUrl)}");
        }).DisableAntiforgery();

        app.MapPost("/auth/logout", async (SignInManager<ApplicationUser> signInManager) =>
        {
            await signInManager.SignOutAsync();
            return Results.Redirect("/");
        }).DisableAntiforgery();

        app.MapGet("/auth/external/{provider}", (
            string provider,
            string? returnUrl,
            SignInManager<ApplicationUser> signInManager,
            OAuthProviderStatusService oauthStatus) =>
        {
            if (!oauthStatus.IsProviderConfigured(provider))
            {
                return Results.Redirect($"/konto/login?error=oauth-not-configured&provider={Uri.EscapeDataString(provider)}");
            }

            var safeReturn = IsLocalUrl(returnUrl) ? returnUrl! : "/portal";
            var redirectUrl = $"/auth/external-callback?returnUrl={Uri.EscapeDataString(safeReturn)}";
            var props = signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
            return Results.Challenge(props, [provider]);
        });

        app.MapGet("/auth/external-callback", async (
            string? returnUrl,
            string? remoteError,
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager) =>
        {
            var safeReturn = IsLocalUrl(returnUrl) ? returnUrl! : "/portal";
            if (!string.IsNullOrEmpty(remoteError))
            {
                return Results.Redirect($"/konto/login?error=external");
            }

            var info = await signInManager.GetExternalLoginInfoAsync();
            if (info is null)
            {
                return Results.Redirect("/konto/login?error=external");
            }

            var signInResult = await signInManager.ExternalLoginSignInAsync(
                info.LoginProvider,
                info.ProviderKey,
                isPersistent: true,
                bypassTwoFactor: true);

            if (signInResult.Succeeded)
            {
                return Results.LocalRedirect(safeReturn);
            }

            var email = info.Principal.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrWhiteSpace(email))
            {
                return Results.Redirect("/konto/login?error=external-no-email");
            }

            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                var name = info.Principal.FindFirstValue(ClaimTypes.Name) ?? email.Split('@')[0];
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    DisplayName = name,
                    EmailConfirmed = true,
                    IsActive = true
                };
                var createResult = await userManager.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    return Results.Redirect("/konto/login?error=external");
                }
                await userManager.AddToRoleAsync(user, AppRoles.Benutzer);
            }

            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                await userManager.UpdateAsync(user);
            }

            await userManager.AddLoginAsync(user, info);
            await signInManager.SignInAsync(user, isPersistent: true);
            return Results.LocalRedirect(safeReturn);
        });

        app.MapGet("/api/kalender/export.ics", async (
            HttpContext ctx,
            CalendarQueryService calendarService,
            IConfiguration config) =>
        {
            var userId = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier);
            var isAdmin = ctx.User.IsInRole(AppRoles.Admin);
            var start = DateOnly.FromDateTime(DateTime.Today.AddMonths(-1));
            var end = DateOnly.FromDateTime(DateTime.Today.AddMonths(9));

            var occurrences = await calendarService.GetOccurrencesForUserAsync(userId, isAdmin, start, end);
            var parishName = config["Parish:Name"] ?? "Kirchgemeinde";
            var ics = IcsCalendarBuilder.BuildIcs(parishName, occurrences);

            return Results.File(
                Encoding.UTF8.GetBytes(ics),
                "text/calendar; charset=utf-8",
                "gemeindekalender.ics");
        }).RequireAuthorization();

        app.MapGet("/medien/{fileName}", (string fileName, IWebHostEnvironment env) =>
        {
            var safeName = Path.GetFileName(fileName);
            if (string.IsNullOrWhiteSpace(safeName)) return Results.NotFound();

            var fullPath = Path.Combine(env.ContentRootPath, "App_Data", "uploads", safeName);
            if (!File.Exists(fullPath)) return Results.NotFound();

            var contentType = Path.GetExtension(safeName).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".svg" => "image/svg+xml",
                ".pdf" => "application/pdf",
                ".mp3" => "audio/mpeg",
                ".m4a" => "audio/mp4",
                _ => "application/octet-stream"
            };

            return Results.File(fullPath, contentType);
        }).AllowAnonymous();

        app.MapGet("/api/kirchenvorstand/protokolle/datei/{fileName}", (string fileName, IWebHostEnvironment env) =>
        {
            var safeName = Path.GetFileName(fileName);
            if (string.IsNullOrWhiteSpace(safeName)) return Results.NotFound();

            var fullPath = Path.Combine(env.ContentRootPath, "App_Data", "kv-protokolle", safeName);
            if (!File.Exists(fullPath)) return Results.NotFound();

            var contentType = Path.GetExtension(safeName).ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".odt" => "application/vnd.oasis.opendocument.text",
                ".md" => "text/markdown; charset=utf-8",
                ".txt" => "text/plain; charset=utf-8",
                _ => "application/octet-stream"
            };

            return Results.File(fullPath, contentType);
        }).RequireAuthorization(policy => policy.RequireRole(AppRoles.Admin, AppRoles.Kirchenvorstand));

        app.MapGet("/api/tickets/fotos/{fileName}", (string fileName, IWebHostEnvironment env) =>
        {
            var safeName = Path.GetFileName(fileName);
            if (string.IsNullOrWhiteSpace(safeName)) return Results.NotFound();

            var fullPath = Path.Combine(env.ContentRootPath, "App_Data", "ticket-photos", safeName);
            if (!File.Exists(fullPath)) return Results.NotFound();

            var contentType = Path.GetExtension(safeName).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                _ => "application/octet-stream"
            };

            return Results.File(fullPath, contentType);
        }).RequireAuthorization();

        app.MapGet("/api/admin/backups/{fileName}", (string fileName, BackupService backupService) =>
        {
            var fullPath = backupService.GetStoredBackupFilePath(fileName, isAdmin: true);
            if (fullPath is null) return Results.NotFound();
            return Results.File(fullPath, "application/zip", Path.GetFileName(fullPath));
        }).RequireAuthorization(policy => policy.RequireRole(AppRoles.Admin));

        app.MapGet("/healthz", async (IDbContextFactory<ApplicationDbContext> dbFactory, CancellationToken ct) =>
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var canConnect = await db.Database.CanConnectAsync(ct);
            return canConnect
                ? Results.Ok(new { status = "ok" })
                : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }).AllowAnonymous();

        return app;
    }

    private static bool IsLocalUrl(string? url)
    {
        return !string.IsNullOrWhiteSpace(url)
            && url.StartsWith('/')
            && !url.StartsWith("//", StringComparison.Ordinal)
            && !url.StartsWith("/\\", StringComparison.Ordinal);
    }
}
