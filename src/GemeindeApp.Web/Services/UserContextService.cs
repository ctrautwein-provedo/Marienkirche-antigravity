using System.Security.Claims;
using GemeindeApp.Core.Authorization;
using GemeindeApp.Infrastructure.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Web.Services;

public sealed record CurrentUserContext(
    string UserId,
    string Email,
    string DisplayName,
    bool IsAdmin,
    bool CanPlanWorship,
    bool CanEditCms,
    bool CanAccessKirchenvorstand);

public sealed class UserContextService
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;

    public UserContextService(IDbContextFactory<ApplicationDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<CurrentUserContext?> ResolveAsync(AuthenticationStateProvider authProvider)
    {
        var state = await authProvider.GetAuthenticationStateAsync();
        var principal = state.User;
        if (principal.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);

        await using var db = await _dbFactory.CreateDbContextAsync();
        var user = string.IsNullOrEmpty(userId)
            ? null
            : await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);

        var healedByEmail = false;
        if (user is null)
        {
            var email = principal.FindFirstValue(ClaimTypes.Email) ?? principal.Identity?.Name;
            if (!string.IsNullOrWhiteSpace(email))
            {
                var normalized = email.Trim().ToUpperInvariant();
                user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.NormalizedEmail == normalized);
                healedByEmail = user is not null;
            }
        }

        if (user is null || !user.IsActive)
        {
            return null;
        }

        bool isAdmin;
        bool isPlaner;
        bool isRedakteur;
        bool isKirchenvorstand;

        if (healedByEmail)
        {
            var roleNames = await (
                from ur in db.UserRoles.AsNoTracking()
                join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                where ur.UserId == user.Id
                select r.Name
            ).ToListAsync();

            isAdmin = roleNames.Contains(AppRoles.Admin);
            isPlaner = roleNames.Contains(AppRoles.GottesdienstPlaner);
            isRedakteur = roleNames.Contains(AppRoles.Redakteur);
            isKirchenvorstand = roleNames.Contains(AppRoles.Kirchenvorstand);
        }
        else
        {
            isAdmin = principal.IsInRole(AppRoles.Admin);
            isPlaner = principal.IsInRole(AppRoles.GottesdienstPlaner);
            isRedakteur = principal.IsInRole(AppRoles.Redakteur);
            isKirchenvorstand = principal.IsInRole(AppRoles.Kirchenvorstand);
        }

        return new CurrentUserContext(
            UserId: user.Id,
            Email: user.Email ?? principal.FindFirstValue(ClaimTypes.Email) ?? "",
            DisplayName: user.DisplayName is { Length: > 0 } dn ? dn : (principal.Identity?.Name ?? "Mitglied"),
            IsAdmin: isAdmin,
            CanPlanWorship: isAdmin || isPlaner,
            CanEditCms: isAdmin || isRedakteur,
            CanAccessKirchenvorstand: isAdmin || isKirchenvorstand);
    }
}
