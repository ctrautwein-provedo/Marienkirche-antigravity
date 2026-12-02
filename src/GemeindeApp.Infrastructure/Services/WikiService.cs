using System.Text.RegularExpressions;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Services;

public sealed partial class WikiService
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
    private readonly ParishLiveNotifier _notifier;

    public WikiService(IDbContextFactory<ApplicationDbContext> dbFactory, ParishLiveNotifier notifier)
    {
        _dbFactory = dbFactory;
        _notifier = notifier;
    }

    public async Task<IReadOnlyList<WikiPage>> GetAccessiblePagesAsync(
        string userId,
        bool isAdmin,
        bool canAccessKirchenvorstand = false,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var allowKv = isAdmin || canAccessKirchenvorstand;
        var memberGroupIds = isAdmin
            ? new HashSet<int>()
            : (await db.GroupMemberships
                .Where(m => m.UserId == userId && m.Status == MembershipStatus.Active)
                .Select(m => m.GroupId)
                .ToListAsync(ct)).ToHashSet();

        var pages = await db.WikiPages
            .Include(p => p.Group)
            .Include(p => p.UpdatedByUser)
            .Include(p => p.BuffetItems)
            .OrderByDescending(p => p.EnableBuffetList)
            .ThenBy(p => p.Title)
            .ToListAsync(ct);

        if (isAdmin) return pages;

        return pages
            .Where(p => p.IsKirchenvorstandOnly
                ? allowKv
                : (p.GroupId is null || memberGroupIds.Contains(p.GroupId.Value)))
            .ToList();
    }

    public async Task<WikiPage?> GetPageBySlugAsync(
        string slug,
        string userId,
        bool isAdmin,
        bool canAccessKirchenvorstand = false,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var page = await db.WikiPages
            .Include(p => p.Group)
            .Include(p => p.UpdatedByUser)
            .Include(p => p.BuffetItems.OrderBy(b => b.SortOrder).ThenBy(b => b.Id))
                .ThenInclude(b => b.ClaimedByUser)
            .Include(p => p.Revisions.OrderByDescending(r => r.EditedAt))
                .ThenInclude(r => r.EditedByUser)
            .FirstOrDefaultAsync(p => p.Slug == slug, ct);

        if (page is null) return null;

        await EnsureCanAccessPageAsync(db, page.GroupId, page.IsKirchenvorstandOnly, userId, isAdmin, canAccessKirchenvorstand, ct);
        return page;
    }

    public async Task<WikiPage> CreatePageAsync(
        string title,
        string category,
        string markdownContent,
        int? groupId,
        bool enableBuffetList,
        string? buffetTitle,
        string userId,
        bool isAdmin,
        bool isKirchenvorstandOnly = false,
        bool canAccessKirchenvorstand = false,
        CancellationToken ct = default)
    {
        var effectiveGroupId = isKirchenvorstandOnly ? null : groupId;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await EnsureCanAccessPageAsync(db, effectiveGroupId, isKirchenvorstandOnly, userId, isAdmin, canAccessKirchenvorstand, ct);

        var baseSlug = Slugify(title);
        var slug = baseSlug;
        var suffix = 2;
        while (await db.WikiPages.AnyAsync(p => p.Slug == slug, ct))
        {
            slug = $"{baseSlug}-{suffix++}";
        }

        var page = new WikiPage
        {
            Slug = slug,
            Title = title.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? (isKirchenvorstandOnly ? "Kirchenvorstand" : "Allgemein") : category.Trim(),
            MarkdownContent = markdownContent,
            GroupId = effectiveGroupId,
            IsKirchenvorstandOnly = isKirchenvorstandOnly,
            EnableBuffetList = enableBuffetList,
            BuffetTitle = enableBuffetList ? (string.IsNullOrWhiteSpace(buffetTitle) ? "Mitbring- & Helferliste" : buffetTitle.Trim()) : null,
            UpdatedAt = DateTime.UtcNow,
            UpdatedByUserId = userId
        };

        db.WikiPages.Add(page);
        await db.SaveChangesAsync(ct);

        db.WikiRevisions.Add(new WikiRevision
        {
            WikiPageId = page.Id,
            MarkdownContent = markdownContent,
            Summary = "Seite erstellt",
            EditedAt = DateTime.UtcNow,
            EditedByUserId = userId
        });
        await db.SaveChangesAsync(ct);
        _notifier.NotifyWikiChanged(page.Id);
        return page;
    }

    public async Task UpdatePageAsync(
        int pageId,
        string title,
        string category,
        string markdownContent,
        bool enableBuffetList,
        string? buffetTitle,
        string? revisionSummary,
        string userId,
        bool isAdmin,
        bool canAccessKirchenvorstand = false,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var page = await db.WikiPages.FindAsync([pageId], ct)
            ?? throw new InvalidOperationException("Wiki-Seite nicht gefunden.");

        await EnsureCanAccessPageAsync(db, page.GroupId, page.IsKirchenvorstandOnly, userId, isAdmin, canAccessKirchenvorstand, ct);

        page.Title = title.Trim();
        page.Category = string.IsNullOrWhiteSpace(category) ? "Allgemein" : category.Trim();
        page.MarkdownContent = markdownContent;
        page.EnableBuffetList = enableBuffetList;
        page.BuffetTitle = enableBuffetList
            ? (string.IsNullOrWhiteSpace(buffetTitle) ? "Mitbring- & Helferliste" : buffetTitle.Trim())
            : null;
        page.UpdatedAt = DateTime.UtcNow;
        page.UpdatedByUserId = userId;

        db.WikiRevisions.Add(new WikiRevision
        {
            WikiPageId = page.Id,
            MarkdownContent = markdownContent,
            Summary = string.IsNullOrWhiteSpace(revisionSummary) ? "Aktualisiert" : revisionSummary.Trim(),
            EditedAt = DateTime.UtcNow,
            EditedByUserId = userId
        });

        await db.SaveChangesAsync(ct);
        _notifier.NotifyWikiChanged(page.Id);
    }

    public async Task RestoreRevisionAsync(
        int revisionId,
        string userId,
        bool isAdmin,
        bool canAccessKirchenvorstand = false,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rev = await db.WikiRevisions
            .Include(r => r.WikiPage)
            .FirstOrDefaultAsync(r => r.Id == revisionId, ct)
            ?? throw new InvalidOperationException("Version nicht gefunden.");

        await EnsureCanAccessPageAsync(db, rev.WikiPage.GroupId, rev.WikiPage.IsKirchenvorstandOnly, userId, isAdmin, canAccessKirchenvorstand, ct);

        rev.WikiPage.MarkdownContent = rev.MarkdownContent;
        rev.WikiPage.UpdatedAt = DateTime.UtcNow;
        rev.WikiPage.UpdatedByUserId = userId;

        db.WikiRevisions.Add(new WikiRevision
        {
            WikiPageId = rev.WikiPageId,
            MarkdownContent = rev.MarkdownContent,
            Summary = $"Stand vom {rev.EditedAt.ToLocalTime():dd.MM.yyyy HH:mm} wiederhergestellt",
            EditedAt = DateTime.UtcNow,
            EditedByUserId = userId
        });

        await db.SaveChangesAsync(ct);
        _notifier.NotifyWikiChanged(rev.WikiPageId);
    }

    public async Task AddBuffetItemAsync(
        int pageId,
        string itemName,
        string? note,
        bool claimImmediately,
        string userId,
        string displayName,
        bool isAdmin,
        bool canAccessKirchenvorstand = false,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var page = await db.WikiPages.FindAsync([pageId], ct)
            ?? throw new InvalidOperationException("Wiki-Seite nicht gefunden.");

        await EnsureCanAccessPageAsync(db, page.GroupId, page.IsKirchenvorstandOnly, userId, isAdmin, canAccessKirchenvorstand, ct);

        var maxOrder = await db.WikiBuffetItems
            .Where(b => b.WikiPageId == pageId)
            .Select(b => (int?)b.SortOrder)
            .MaxAsync(ct) ?? 0;

        db.WikiBuffetItems.Add(new WikiBuffetItem
        {
            WikiPageId = pageId,
            ItemName = itemName.Trim(),
            NeededCount = 1,
            ClaimedByUserId = claimImmediately ? userId : null,
            ClaimedByDisplayName = claimImmediately ? displayName : null,
            DietaryOrHelperNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            SortOrder = maxOrder + 1
        });

        await db.SaveChangesAsync(ct);
        _notifier.NotifyWikiChanged(pageId);
    }

    public async Task ClaimBuffetItemAsync(
        int itemId,
        string userId,
        string displayName,
        string? note,
        bool isAdmin,
        bool canAccessKirchenvorstand = false,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var item = await db.WikiBuffetItems
            .Include(b => b.WikiPage)
            .FirstOrDefaultAsync(b => b.Id == itemId, ct)
            ?? throw new InvalidOperationException("Eintrag nicht gefunden.");

        await EnsureCanAccessPageAsync(db, item.WikiPage.GroupId, item.WikiPage.IsKirchenvorstandOnly, userId, isAdmin, canAccessKirchenvorstand, ct);

        if (!string.IsNullOrEmpty(item.ClaimedByUserId) && item.ClaimedByUserId != userId)
        {
            throw new InvalidOperationException("Dieser Beitrag wird bereits von jemand anderem mitgebracht.");
        }

        item.ClaimedByUserId = userId;
        item.ClaimedByDisplayName = displayName;
        if (!string.IsNullOrWhiteSpace(note))
        {
            item.DietaryOrHelperNote = note.Trim();
        }

        await db.SaveChangesAsync(ct);
        _notifier.NotifyWikiChanged(item.WikiPageId);
    }

    public async Task UnclaimBuffetItemAsync(
        int itemId,
        string userId,
        bool isAdmin,
        bool canAccessKirchenvorstand = false,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var item = await db.WikiBuffetItems
            .Include(b => b.WikiPage)
            .FirstOrDefaultAsync(b => b.Id == itemId, ct)
            ?? throw new InvalidOperationException("Eintrag nicht gefunden.");

        await EnsureCanAccessPageAsync(db, item.WikiPage.GroupId, item.WikiPage.IsKirchenvorstandOnly, userId, isAdmin, canAccessKirchenvorstand, ct);

        if (item.ClaimedByUserId != userId && !isAdmin)
        {
            throw new UnauthorizedAccessException("Sie können nur Ihre eigene Zusage zurückziehen.");
        }

        item.ClaimedByUserId = null;
        item.ClaimedByDisplayName = null;
        await db.SaveChangesAsync(ct);
        _notifier.NotifyWikiChanged(item.WikiPageId);
    }

    public async Task DeleteBuffetItemAsync(
        int itemId,
        string userId,
        bool isAdmin,
        bool canAccessKirchenvorstand = false,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var item = await db.WikiBuffetItems
            .Include(b => b.WikiPage)
            .FirstOrDefaultAsync(b => b.Id == itemId, ct);
        if (item is null) return;

        await EnsureCanAccessPageAsync(db, item.WikiPage.GroupId, item.WikiPage.IsKirchenvorstandOnly, userId, isAdmin, canAccessKirchenvorstand, ct);

        var pageId = item.WikiPageId;
        db.WikiBuffetItems.Remove(item);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyWikiChanged(pageId);
    }

    public async Task DeletePageAsync(int pageId, bool isAdmin, CancellationToken ct = default)
    {
        if (!isAdmin)
        {
            throw new UnauthorizedAccessException("Nur Administratoren dürfen Wiki-Seiten löschen.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var page = await db.WikiPages
            .Include(p => p.Revisions)
            .Include(p => p.BuffetItems)
            .FirstOrDefaultAsync(p => p.Id == pageId, ct);
        if (page is null) return;

        if (page.Revisions.Count > 0)
        {
            db.WikiRevisions.RemoveRange(page.Revisions);
        }

        if (page.BuffetItems.Count > 0)
        {
            db.WikiBuffetItems.RemoveRange(page.BuffetItems);
        }

        db.WikiPages.Remove(page);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyWikiChanged(pageId);
    }

    private static async Task EnsureCanAccessPageAsync(
        ApplicationDbContext db,
        int? groupId,
        bool isKirchenvorstandOnly,
        string userId,
        bool isAdmin,
        bool canAccessKirchenvorstand,
        CancellationToken ct)
    {
        if (isKirchenvorstandOnly)
        {
            if (isAdmin || canAccessKirchenvorstand) return;
            throw new UnauthorizedAccessException("Diese Wiki-Seite ist ausschließlich für den Kirchenvorstand freigegeben.");
        }

        if (!groupId.HasValue || isAdmin) return;

        var isMember = await db.GroupMemberships.AnyAsync(
            m => m.GroupId == groupId.Value && m.UserId == userId && m.Status == MembershipStatus.Active,
            ct);

        if (!isMember)
        {
            throw new UnauthorizedAccessException("Diese Wiki-Seite gehört zu einer geschlossenen Gruppe.");
        }
    }

    private static string Slugify(string title)
    {
        var lower = title.Trim().ToLowerInvariant()
            .Replace("ä", "ae")
            .Replace("ö", "oe")
            .Replace("ü", "ue")
            .Replace("ß", "ss");
        var cleaned = NonAlphaNumRegex().Replace(lower, "-").Trim('-');
        return string.IsNullOrWhiteSpace(cleaned) ? "wiki-seite" : cleaned;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphaNumRegex();
}
