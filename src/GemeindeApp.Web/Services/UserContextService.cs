using System.Security.Claims;
using GemeindeApp.Core.Authorization;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Web.Services;

public sealed record CurrentUserContext(
    string UserId,
    string Email,
    string DisplayName,
    bool IsAdmin,
    bool CanPlanWorship);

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
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        await using var db = await _dbFactory.CreateDbContextAsync();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);

        var isAdmin = principal.IsInRole(AppRoles.Admin);
        var isPlaner = principal.IsInRole(AppRoles.GottesdienstPlaner);

        return new CurrentUserContext(
            UserId: userId,
            Email: user?.Email ?? principal.FindFirstValue(ClaimTypes.Email) ?? "",
            DisplayName: user?.DisplayName is { Length: > 0 } dn ? dn : (principal.Identity.Name ?? "Mitglied"),
            IsAdmin: isAdmin,
            CanPlanWorship: isAdmin || isPlaner);
    }
}
