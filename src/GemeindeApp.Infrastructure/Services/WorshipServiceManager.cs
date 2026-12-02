using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Services;

public sealed record WorshipAssignmentInput(
    ServiceRoleType RoleType,
    string? CustomRoleTitle,
    string? AssignedUserId,
    int? AssignedGroupId,
    bool AllowSelfSignup,
    string? Notes);

public sealed class WorshipServiceManager
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
    private readonly ParishLiveNotifier _notifier;

    public WorshipServiceManager(IDbContextFactory<ApplicationDbContext> dbFactory, ParishLiveNotifier notifier)
    {
        _dbFactory = dbFactory;
        _notifier = notifier;
    }

    public async Task<IReadOnlyList<WorshipService>> GetUpcomingServicesAsync(DateTime? fromLocal = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var cutoff = fromLocal ?? DateTime.Today.AddDays(-1);
        return await db.WorshipServices
            .Include(s => s.Assignments)
                .ThenInclude(a => a.AssignedUser)
            .Include(s => s.Assignments)
                .ThenInclude(a => a.AssignedGroup)
            .Where(s => s.StartLocal >= cutoff)
            .OrderBy(s => s.StartLocal)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<WorshipService>> GetAllServicesAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.WorshipServices
            .Include(s => s.Assignments)
                .ThenInclude(a => a.AssignedUser)
            .Include(s => s.Assignments)
                .ThenInclude(a => a.AssignedGroup)
            .OrderBy(s => s.StartLocal)
            .ToListAsync(ct);
    }

    public async Task<WorshipService?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.WorshipServices
            .Include(s => s.Assignments)
                .ThenInclude(a => a.AssignedUser)
            .Include(s => s.Assignments)
                .ThenInclude(a => a.AssignedGroup)
            .FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task<WorshipService> CreateOrUpdateServiceAsync(
        int? serviceId,
        string title,
        string? liturgicalDay,
        DateTime startLocal,
        DateTime endLocal,
        string location,
        bool hasCommunion,
        bool hasBaptism,
        bool isFamilyService,
        bool hasChurchCoffee,
        string? specialFeatures,
        string? offeringPurpose,
        string? internalNotes,
        IReadOnlyList<WorshipAssignmentInput> assignments,
        bool canPlanWorship,
        CancellationToken ct = default)
    {
        if (!canPlanWorship)
        {
            throw new UnauthorizedAccessException("Nur Admins oder Gottesdienst-Planer dürfen Gottesdienste anlegen oder bearbeiten.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        WorshipService entity;
        if (serviceId.HasValue)
        {
            entity = await db.WorshipServices
                .Include(s => s.Assignments)
                .FirstOrDefaultAsync(s => s.Id == serviceId.Value, ct)
                ?? throw new InvalidOperationException("Gottesdienst nicht gefunden.");

            db.ServiceAssignments.RemoveRange(entity.Assignments);
            entity.Assignments.Clear();
        }
        else
        {
            entity = new WorshipService();
            db.WorshipServices.Add(entity);
        }

        entity.Title = title.Trim();
        entity.LiturgicalDay = liturgicalDay?.Trim();
        entity.StartLocal = startLocal;
        entity.EndLocal = endLocal > startLocal ? endLocal : startLocal.AddMinutes(75);
        entity.Location = string.IsNullOrWhiteSpace(location) ? "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)" : location.Trim();
        entity.HasCommunion = hasCommunion;
        entity.HasBaptism = hasBaptism;
        entity.IsFamilyService = isFamilyService;
        entity.HasChurchCoffee = hasChurchCoffee;
        entity.SpecialFeatures = specialFeatures?.Trim();
        entity.OfferingPurpose = offeringPurpose?.Trim();
        entity.InternalNotes = internalNotes?.Trim();

        foreach (var item in assignments)
        {
            var hasPerson = !string.IsNullOrWhiteSpace(item.AssignedUserId);
            var hasGroup = item.AssignedGroupId.HasValue;

            entity.Assignments.Add(new ServiceAssignment
            {
                RoleType = item.RoleType,
                CustomRoleTitle = item.CustomRoleTitle?.Trim(),
                AssignedUserId = hasPerson ? item.AssignedUserId : null,
                AssignedGroupId = hasGroup ? item.AssignedGroupId : null,
                AllowSelfSignup = item.AllowSelfSignup,
                Status = (hasPerson || hasGroup) ? AssignmentStatus.Assigned : AssignmentStatus.Open,
                Notes = item.Notes?.Trim()
            });
        }

        await db.SaveChangesAsync(ct);
        _notifier.NotifyWorshipChanged();
        return entity;
    }

    public async Task DeleteServiceAsync(int serviceId, bool canPlanWorship, CancellationToken ct = default)
    {
        if (!canPlanWorship)
        {
            throw new UnauthorizedAccessException("Keine Berechtigung zum Löschen von Gottesdiensten.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entity = await db.WorshipServices.FindAsync([serviceId], ct);
        if (entity is null) return;

        db.WorshipServices.Remove(entity);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyWorshipChanged();
    }

    public async Task SelfSignupForSlotAsync(int assignmentId, string userId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var slot = await db.ServiceAssignments.FindAsync([assignmentId], ct)
            ?? throw new InvalidOperationException("Dienst-Eintrag nicht gefunden.");

        if (!slot.AllowSelfSignup)
        {
            throw new InvalidOperationException("Dieser Dienst ist nicht zur Selbsteintragung freigegeben.");
        }

        if (!string.IsNullOrEmpty(slot.AssignedUserId) || slot.AssignedGroupId.HasValue)
        {
            throw new InvalidOperationException("Dieser Dienst wurde bereits vergeben.");
        }

        slot.AssignedUserId = userId;
        slot.Status = AssignmentStatus.Confirmed;
        await db.SaveChangesAsync(ct);
        _notifier.NotifyWorshipChanged();
    }

    public async Task UpdateMyAssignmentStatusAsync(int assignmentId, string userId, bool confirm, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var slot = await db.ServiceAssignments.FindAsync([assignmentId], ct)
            ?? throw new InvalidOperationException("Dienst-Eintrag nicht gefunden.");

        if (slot.AssignedUserId != userId)
        {
            throw new UnauthorizedAccessException("Sie sind für diesen Dienst nicht eingetragen.");
        }

        if (confirm)
        {
            slot.Status = AssignmentStatus.Confirmed;
        }
        else
        {
            if (slot.AllowSelfSignup)
            {
                slot.AssignedUserId = null;
                slot.Status = AssignmentStatus.Open;
            }
            else
            {
                slot.Status = AssignmentStatus.Declined;
            }
        }

        await db.SaveChangesAsync(ct);
        _notifier.NotifyWorshipChanged();
    }
}
