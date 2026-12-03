using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using GemeindeApp.Core.Calendar;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GemeindeApp.Infrastructure.Services;

public sealed record PublicWorshipDto(
    int Id,
    string Title,
    string? LiturgicalDay,
    DateTime StartLocal,
    DateTime EndLocal,
    string Location,
    IReadOnlyList<string> Badges,
    string? PastorName,
    string? MusicName,
    string? OfferingPurpose);

public sealed record PublicGroupDto(
    int Id,
    string Name,
    GroupCategory Category,
    string Description,
    string? RegularScheduleText,
    string? MeetingPlace,
    GroupJoinMode JoinMode);

public sealed partial class CmsService
{
    private static readonly HashSet<string> AllowedMediaExtensions =
        [".jpg", ".jpeg", ".png", ".webp", ".svg", ".pdf", ".mp3", ".m4a"];

    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
    private readonly EmailNotificationService _emailService;
    private readonly ParishLiveNotifier _notifier;
    private readonly IConfiguration? _configuration;

    public CmsService(
        IDbContextFactory<ApplicationDbContext> dbFactory,
        EmailNotificationService emailService,
        ParishLiveNotifier notifier,
        IConfiguration? configuration = null)
    {
        _dbFactory = dbFactory;
        _emailService = emailService;
        _notifier = notifier;
        _configuration = configuration;
    }

    public int GetNewsletterRetentionMonths()
    {
        var configured = _configuration?.GetValue<int?>("Newsletter:RetentionMonths");
        return configured is > 0 ? configured.Value : 12;
    }

    // -------------------------------------------------------------------------
    // Public Read Queries (Anonymous-safe, strict privacy filtering)
    // -------------------------------------------------------------------------

    public async Task<IReadOnlyList<CmsPage>> GetMainNavPagesAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.CmsPages
            .AsNoTracking()
            .Include(p => p.ChildPages.Where(c => c.IsPublished).OrderBy(c => c.SortOrder))
            .Where(p => p.IsPublished && p.ShowInMainNav)
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);
    }

    public async Task<CmsPage?> GetPageBySlugAsync(string slug, bool includeDrafts, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var page = await db.CmsPages
            .AsNoTracking()
            .Include(p => p.ParentPage)
            .Include(p => p.ChildPages.Where(c => includeDrafts || c.IsPublished).OrderBy(c => c.SortOrder))
            .Include(p => p.Blocks.Where(b => includeDrafts || b.IsVisible).OrderBy(b => b.SortOrder).ThenBy(b => b.Id))
            .FirstOrDefaultAsync(p => p.Slug == slug, ct);

        if (page is null) return null;
        if (!includeDrafts && !page.IsPublished) return null;

        return page;
    }

    public async Task<IReadOnlyList<CmsPage>> GetAllPagesForEditorAsync(bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.CmsPages
            .AsNoTracking()
            .Include(p => p.ParentPage)
            .Include(p => p.Blocks.OrderBy(b => b.SortOrder).ThenBy(b => b.Id))
            .OrderByDescending(p => p.ShowInMainNav)
            .ThenBy(p => p.ParentPageId ?? p.Id)
            .ThenBy(p => p.SortOrder)
            .ThenBy(p => p.Id)
            .ToListAsync(ct);
    }

    public async Task<CmsPage?> GetPageByIdForEditorAsync(int id, bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.CmsPages
            .AsNoTracking()
            .Include(p => p.ParentPage)
            .Include(p => p.ChildPages.OrderBy(c => c.SortOrder))
            .Include(p => p.Blocks.OrderBy(b => b.SortOrder).ThenBy(b => b.Id))
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task<IReadOnlyList<PublicWorshipDto>> GetPublicWorshipPreviewAsync(int take = 4, DateTime? fromLocal = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var cutoff = fromLocal ?? DateTime.Today;

        var services = await db.WorshipServices
            .AsNoTracking()
            .Include(s => s.Assignments)
                .ThenInclude(a => a.AssignedUser)
            .Include(s => s.Assignments)
                .ThenInclude(a => a.AssignedGroup)
            .Where(s => s.StartLocal >= cutoff)
            .OrderBy(s => s.StartLocal)
            .Take(take)
            .ToListAsync(ct);

        return services.Select(s =>
        {
            var badges = new List<string>();
            if (s.HasCommunion) badges.Add("Abendmahl");
            if (s.HasBaptism) badges.Add("Taufe");
            if (s.IsFamilyService) badges.Add("Familie");
            if (s.HasChurchCoffee) badges.Add("Kirchenkaffee");
            if (!string.IsNullOrWhiteSpace(s.SpecialFeatures)) badges.Add(s.SpecialFeatures);

            // Strictly expose only Pfarrperson and Musik — never Kirchner, Lektor, Technik, or self-signup slots
            var pastor = s.Assignments
                .Where(a => a.RoleType == ServiceRoleType.Pfarrperson)
                .Select(a => a.AssignedGroup?.Name ?? a.AssignedUser?.DisplayName)
                .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

            var music = string.Join(", ", s.Assignments
                .Where(a => a.RoleType == ServiceRoleType.Musik)
                .Select(a => a.AssignedGroup?.Name ?? a.AssignedUser?.DisplayName)
                .Where(x => !string.IsNullOrWhiteSpace(x)));

            return new PublicWorshipDto(
                s.Id,
                s.Title,
                s.LiturgicalDay,
                s.StartLocal,
                s.EndLocal,
                s.Location,
                badges,
                pastor,
                string.IsNullOrWhiteSpace(music) ? null : music,
                s.OfferingPurpose);
        }).ToList();
    }

    public async Task<IReadOnlyList<CalendarOccurrence>> GetPublicOccurrencesAsync(
        bool concertsOnly,
        int take = 6,
        DateOnly? fromDate = null,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var start = fromDate ?? DateOnly.FromDateTime(DateTime.Today);
        var end = start.AddMonths(7);

        var query = db.CalendarEvents
            .AsNoTracking()
            .Include(e => e.Group)
            .Where(e => e.IsPublicToParish);

        if (concertsOnly)
        {
            query = query.Where(e => e.Category == EventCategory.Konzert);
        }

        var events = await query.ToListAsync(ct);

        return events
            .SelectMany(e => RecurrenceEngine.ExpandEvent(e, start, end))
            .OrderBy(o => o.StartLocal)
            .Take(take)
            .ToList();
    }

    public async Task<IReadOnlyList<PublicGroupDto>> GetPublicGroupsAsync(GroupCategory[] categories, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.ParishGroups.AsNoTracking();
        if (categories.Length > 0)
        {
            query = query.Where(g => categories.Contains(g.Category));
        }

        return await query
            .OrderBy(g => g.Name)
            .Select(g => new PublicGroupDto(
                g.Id,
                g.Name,
                g.Category,
                g.Description,
                g.RegularScheduleText,
                g.MeetingPlace,
                g.JoinMode))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CmsNewsItem>> GetVisibleNewsAsync(
        string? pillarSlug = null,
        int take = 20,
        DateTime? nowUtc = null,
        CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var now = nowUtc ?? DateTime.UtcNow;

        var query = db.CmsNewsItems
            .AsNoTracking()
            .Where(n => n.IsPublished
                        && n.PublishedAtUtc <= now
                        && (n.ExpiresAtUtc == null || n.ExpiresAtUtc > now));

        if (!string.IsNullOrWhiteSpace(pillarSlug))
        {
            query = query.Where(n => n.PillarSlug == pillarSlug);
        }

        return await query
            .OrderByDescending(n => n.IsPinned)
            .ThenByDescending(n => n.PublishedAtUtc)
            .Take(take)
            .ToListAsync(ct);
    }

    public async Task<CmsNewsItem?> GetNewsBySlugAsync(string slug, bool includeDrafts, DateTime? nowUtc = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var item = await db.CmsNewsItems.AsNoTracking().FirstOrDefaultAsync(n => n.Slug == slug, ct);
        if (item is null) return null;

        if (!includeDrafts)
        {
            var now = nowUtc ?? DateTime.UtcNow;
            if (!item.IsPublished || item.PublishedAtUtc > now || (item.ExpiresAtUtc.HasValue && item.ExpiresAtUtc.Value <= now))
            {
                return null;
            }
        }

        return item;
    }

    public async Task<IReadOnlyList<CmsContactPerson>> GetContactsAsync(string? departmentFilter = null, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var query = db.CmsContacts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(departmentFilter))
        {
            var filter = departmentFilter.Trim();
            query = query.Where(c => c.Department == filter);
        }

        return await query.OrderBy(c => c.SortOrder).ThenBy(c => c.Id).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CmsNewsletterIssue>> GetPublishedNewsletterIssuesAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var items = await db.CmsNewsletterIssues
            .AsNoTracking()
            .Where(i => i.IsPublished)
            .ToListAsync(ct);
        return items
            .OrderByDescending(i => i.PeriodStart ?? i.PublishedDate)
            .ThenByDescending(i => i.PublishedDate)
            .ThenByDescending(i => i.Id)
            .ToList();
    }

    public async Task<(CmsNewsletterSubscriber Subscriber, OutboxEmail Email)> SubscribeNewsletterAsync(
        string email,
        string baseUrl,
        CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized) || !normalized.Contains('@'))
        {
            throw new ArgumentException("Bitte eine gültige E-Mail-Adresse angeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var existing = await db.CmsNewsletterSubscribers.FirstOrDefaultAsync(s => s.Email == normalized, ct);
        var confirmToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant();

        if (existing is null)
        {
            existing = new CmsNewsletterSubscriber
            {
                Email = normalized,
                ConfirmationToken = confirmToken,
                UnsubscribeToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant(),
                CreatedAtUtc = DateTime.UtcNow
            };
            db.CmsNewsletterSubscribers.Add(existing);
        }
        else if (!existing.ConfirmedAtUtc.HasValue)
        {
            existing.ConfirmationToken = confirmToken;
        }
        else
        {
            confirmToken = existing.ConfirmationToken;
        }

        await db.SaveChangesAsync(ct);

        var confirmUrl = $"{baseUrl.TrimEnd('/')}/gemeindebrief/bestaetigen?token={Uri.EscapeDataString(confirmToken)}";
        var safeUrl = WebUtility.HtmlEncode(confirmUrl);
        var body = $"""
            <p>Guten Tag,</p>
            <p>vielen Dank für Ihr Interesse am digitalen Gemeindebrief der Ev.-Luth. Marienkirchgemeinde Leipzig-Stötteritz.</p>
            <p>Bitte bestätigen Sie Ihr Abo über folgenden Link (Double-Opt-In):</p>
            <p><a href="{safeUrl}">Gemeindebrief-Abo bestätigen</a></p>
            """;

        var outbox = await _emailService.SendEmailAsync(
            normalized,
            "Bitte bestätigen Sie Ihr Gemeindebrief-Abo (Marienkirche Leipzig-Stötteritz)",
            body,
            confirmUrl,
            "Abo bestätigen",
            ct);

        return (existing, outbox);
    }

    public async Task<bool> ConfirmNewsletterSubscriptionAsync(string token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var sub = await db.CmsNewsletterSubscribers.FirstOrDefaultAsync(s => s.ConfirmationToken == token.Trim(), ct);
        if (sub is null) return false;

        if (!sub.ConfirmedAtUtc.HasValue)
        {
            sub.ConfirmedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        return true;
    }

    public async Task<IReadOnlyList<CmsSermon>> GetPublishedSermonsAsync(int take = 30, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.CmsSermons
            .AsNoTracking()
            .Where(s => s.IsPublished)
            .OrderByDescending(s => s.ServiceDate)
            .ThenByDescending(s => s.Id)
            .Take(take)
            .ToListAsync(ct);
    }

    public async Task<CmsSermon?> GetSermonBySlugAsync(string slug, bool includeDrafts, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var sermon = await db.CmsSermons.AsNoTracking().FirstOrDefaultAsync(s => s.Slug == slug, ct);
        if (sermon is null) return null;
        if (!includeDrafts && !sermon.IsPublished) return null;
        return sermon;
    }

    // -------------------------------------------------------------------------
    // Editor Operations (Admin & Redakteur only)
    // -------------------------------------------------------------------------

    public async Task<CmsPage> SavePageAsync(
        int? id,
        string navTitle,
        string title,
        string? subtitle,
        string? heroBadge,
        string? heroImageUrl,
        string? audienceQuestion,
        string iconEmoji,
        string? primaryCtaText,
        string? primaryCtaUrl,
        string? secondaryCtaText,
        string? secondaryCtaUrl,
        int? parentPageId,
        bool showInMainNav,
        int sortOrder,
        bool isPublished,
        string? editorUserId,
        bool canEditCms,
        bool hasSidebar = false,
        bool highlightSidebar = false,
        CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Bitte einen Seitentitel angeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        CmsPage page;

        if (id.HasValue)
        {
            page = await db.CmsPages.FindAsync([id.Value], ct)
                ?? throw new InvalidOperationException("CMS-Seite nicht gefunden.");
        }
        else
        {
            var baseSlug = Slugify(string.IsNullOrWhiteSpace(navTitle) ? title : navTitle);
            var slug = baseSlug;
            var suffix = 2;
            while (await db.CmsPages.AnyAsync(p => p.Slug == slug, ct))
            {
                slug = $"{baseSlug}-{suffix++}";
            }

            page = new CmsPage { Slug = slug };
            db.CmsPages.Add(page);
        }

        page.NavTitle = string.IsNullOrWhiteSpace(navTitle) ? title.Trim() : navTitle.Trim();
        page.Title = title.Trim();
        page.Subtitle = TrimOrNull(subtitle);
        page.HeroBadge = TrimOrNull(heroBadge);
        page.HeroImageUrl = TrimOrNull(heroImageUrl);
        page.AudienceQuestion = TrimOrNull(audienceQuestion);
        page.IconEmoji = string.IsNullOrWhiteSpace(iconEmoji) ? "⛪" : iconEmoji.Trim();
        page.PrimaryCtaText = TrimOrNull(primaryCtaText);
        page.PrimaryCtaUrl = TrimOrNull(primaryCtaUrl);
        page.SecondaryCtaText = TrimOrNull(secondaryCtaText);
        page.SecondaryCtaUrl = TrimOrNull(secondaryCtaUrl);
        page.ParentPageId = parentPageId == page.Id ? null : parentPageId;
        page.ShowInMainNav = showInMainNav;
        page.HasSidebar = hasSidebar;
        page.HighlightSidebar = hasSidebar && highlightSidebar;
        page.SortOrder = sortOrder;
        page.IsPublished = isPublished;
        page.UpdatedAtUtc = DateTime.UtcNow;
        page.UpdatedByUserId = editorUserId;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("cms");
        return page;
    }

    public async Task DeletePageAsync(int pageId, bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var page = await db.CmsPages.FindAsync([pageId], ct);
        if (page is null) return;
        if (page.ShowInMainNav)
        {
            throw new InvalidOperationException("Haupt-Navigationsseiten der Zielgruppen können nicht gelöscht werden (Entwurf/Ausblenden ist möglich).");
        }

        db.CmsPages.Remove(page);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("cms");
    }

    public async Task<CmsBlock> SaveBlockAsync(
        int? blockId,
        int cmsPageId,
        CmsBlockType blockType,
        string? heading,
        string? subheading,
        string? markdownBody,
        string? imageUrl,
        string imagePosition,
        string? payloadJson,
        bool isVisible,
        bool canEditCms,
        CmsBlockRegion region = CmsBlockRegion.Main,
        CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var page = await db.CmsPages.FindAsync([cmsPageId], ct)
            ?? throw new InvalidOperationException("Zielseite nicht gefunden.");

        CmsBlock block;
        if (blockId.HasValue)
        {
            block = await db.CmsBlocks.FirstOrDefaultAsync(b => b.Id == blockId.Value && b.CmsPageId == cmsPageId, ct)
                ?? throw new InvalidOperationException("Baustein nicht gefunden.");

            if (block.Region != region)
            {
                var maxOrder = await db.CmsBlocks
                    .Where(b => b.CmsPageId == cmsPageId && b.Region == region)
                    .Select(b => (int?)b.SortOrder)
                    .MaxAsync(ct) ?? 0;
                block.Region = region;
                block.SortOrder = maxOrder + 1;
            }
        }
        else
        {
            var maxOrder = await db.CmsBlocks
                .Where(b => b.CmsPageId == cmsPageId && b.Region == region)
                .Select(b => (int?)b.SortOrder)
                .MaxAsync(ct) ?? 0;

            block = new CmsBlock
            {
                CmsPageId = cmsPageId,
                Region = region,
                SortOrder = maxOrder + 1
            };
            db.CmsBlocks.Add(block);
        }

        block.BlockType = blockType;
        block.Heading = TrimOrNull(heading);
        block.Subheading = TrimOrNull(subheading);
        block.MarkdownBody = markdownBody;
        block.ImageUrl = TrimOrNull(imageUrl);
        block.ImagePosition = imagePosition is "left" ? "left" : "right";
        block.PayloadJson = TrimOrNull(payloadJson);
        block.IsVisible = isVisible;
        page.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("cms");
        return block;
    }

    public async Task MoveBlockAsync(int blockId, int direction, bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var current = await db.CmsBlocks.FindAsync([blockId], ct);
        if (current is null) return;

        var siblings = await db.CmsBlocks
            .Where(b => b.CmsPageId == current.CmsPageId && b.Region == current.Region)
            .OrderBy(b => b.SortOrder)
            .ThenBy(b => b.Id)
            .ToListAsync(ct);

        var idx = siblings.FindIndex(b => b.Id == blockId);
        var swapIdx = idx + direction;
        if (idx < 0 || swapIdx < 0 || swapIdx >= siblings.Count) return;

        (siblings[idx], siblings[swapIdx]) = (siblings[swapIdx], siblings[idx]);
        for (var i = 0; i < siblings.Count; i++)
        {
            siblings[i].SortOrder = i + 1;
        }

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("cms");
    }

    public async Task DeleteBlockAsync(int blockId, bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var block = await db.CmsBlocks.FindAsync([blockId], ct);
        if (block is null) return;

        db.CmsBlocks.Remove(block);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("cms");
    }

    public async Task<IReadOnlyList<CmsNewsItem>> GetAllNewsForEditorAsync(bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.CmsNewsItems
            .AsNoTracking()
            .OrderByDescending(n => n.IsPinned)
            .ThenByDescending(n => n.PublishedAtUtc)
            .ToListAsync(ct);
    }

    public async Task<CmsNewsItem> SaveNewsAsync(
        int? id,
        string title,
        string summary,
        string markdownContent,
        string? imageUrl,
        string? pillarSlug,
        string authorName,
        DateTime publishedAtUtc,
        DateTime? expiresAtUtc,
        bool isPinned,
        bool isPublished,
        bool canEditCms,
        CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Bitte eine Überschrift angeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        CmsNewsItem item;

        if (id.HasValue)
        {
            item = await db.CmsNewsItems.FindAsync([id.Value], ct)
                ?? throw new InvalidOperationException("Beitrag nicht gefunden.");
        }
        else
        {
            var baseSlug = Slugify(title);
            var slug = baseSlug;
            var suffix = 2;
            while (await db.CmsNewsItems.AnyAsync(n => n.Slug == slug, ct))
            {
                slug = $"{baseSlug}-{suffix++}";
            }

            item = new CmsNewsItem { Slug = slug };
            db.CmsNewsItems.Add(item);
        }

        item.Title = title.Trim();
        item.Summary = summary.Trim();
        item.MarkdownContent = markdownContent;
        item.ImageUrl = TrimOrNull(imageUrl);
        item.PillarSlug = TrimOrNull(pillarSlug);
        item.AuthorName = string.IsNullOrWhiteSpace(authorName) ? "Pfarramt" : authorName.Trim();
        item.PublishedAtUtc = publishedAtUtc;
        item.ExpiresAtUtc = expiresAtUtc;
        item.IsPinned = isPinned;
        item.IsPublished = isPublished;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("cms");
        return item;
    }

    public async Task DeleteNewsAsync(int id, bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var item = await db.CmsNewsItems.FindAsync([id], ct);
        if (item is null) return;
        db.CmsNewsItems.Remove(item);
        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("cms");
    }

    public async Task<IReadOnlyList<CmsSermon>> GetAllSermonsForEditorAsync(bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.CmsSermons.AsNoTracking().OrderByDescending(s => s.ServiceDate).ThenByDescending(s => s.Id).ToListAsync(ct);
    }

    public async Task<CmsSermon> SaveSermonAsync(
        int? id,
        string title,
        string preacherName,
        string? bibleReference,
        string? liturgicalOccasion,
        DateOnly serviceDate,
        string? summary,
        string markdownContent,
        string? audioUrl,
        bool isPublished,
        bool canEditCms,
        CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Bitte einen Titel für die Predigt angeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        CmsSermon sermon;

        if (id.HasValue)
        {
            sermon = await db.CmsSermons.FindAsync([id.Value], ct)
                ?? throw new InvalidOperationException("Predigt nicht gefunden.");
        }
        else
        {
            var baseSlug = Slugify($"{serviceDate:yyyy-MM-dd}-{title}");
            var slug = baseSlug;
            var suffix = 2;
            while (await db.CmsSermons.AnyAsync(s => s.Slug == slug, ct))
            {
                slug = $"{baseSlug}-{suffix++}";
            }

            sermon = new CmsSermon { Slug = slug };
            db.CmsSermons.Add(sermon);
        }

        sermon.Title = title.Trim();
        sermon.PreacherName = string.IsNullOrWhiteSpace(preacherName) ? "Pfarramt" : preacherName.Trim();
        sermon.BibleReference = TrimOrNull(bibleReference);
        sermon.LiturgicalOccasion = TrimOrNull(liturgicalOccasion);
        sermon.ServiceDate = serviceDate;
        sermon.Summary = TrimOrNull(summary);
        sermon.MarkdownContent = markdownContent;
        sermon.AudioUrl = TrimOrNull(audioUrl);
        sermon.IsPublished = isPublished;

        await db.SaveChangesAsync(ct);
        _notifier.NotifyTopic("cms");
        return sermon;
    }

    public async Task DeleteSermonAsync(int id, bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var sermon = await db.CmsSermons.FindAsync([id], ct);
        if (sermon is null) return;
        db.CmsSermons.Remove(sermon);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CmsNewsletterIssue>> GetAllNewsletterIssuesForEditorAsync(bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.CmsNewsletterIssues.AsNoTracking().OrderByDescending(i => i.PublishedDate).ThenByDescending(i => i.Id).ToListAsync(ct);
    }

    public async Task<(int Total, int Confirmed)> GetSubscriberStatsAsync(bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var total = await db.CmsNewsletterSubscribers.CountAsync(ct);
        var confirmed = await db.CmsNewsletterSubscribers.CountAsync(s => s.ConfirmedAtUtc != null, ct);
        return (total, confirmed);
    }

    public async Task<(CmsMediaAsset PdfAsset, NewsletterPdfAnalysisResult Analysis)> UploadAndAnalyzeNewsletterPdfAsync(
        Stream fileStream,
        string originalFileName,
        string contentType,
        string? altText,
        string uploadsRootPath,
        string? uploaderUserId,
        bool canEditCms,
        CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        var ext = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (ext != ".pdf")
        {
            throw new InvalidOperationException("Bitte eine PDF-Datei (.pdf) für den Gemeindebrief auswählen.");
        }

        var pdfAsset = await SaveMediaUploadAsync(
            fileStream,
            originalFileName,
            string.IsNullOrWhiteSpace(contentType) ? "application/pdf" : contentType,
            "Gemeindebrief",
            altText,
            uploadsRootPath,
            uploaderUserId,
            canEditCms,
            ct);

        var fullPdfPath = Path.Combine(uploadsRootPath, Path.GetFileName(pdfAsset.FileName));

        // 1. Extract period (Start & End) from page 1 text (with filename fallback)
        DateOnly? periodStart = null;
        DateOnly? periodEnd = null;
        try
        {
            var firstPageText = NewsletterPdfAnalyzer.ExtractFirstPageText(fullPdfPath);
            (periodStart, periodEnd) = NewsletterPdfAnalyzer.ExtractPeriodFromText(firstPageText);
        }
        catch
        {
            // Keep graceful fallback below
        }

        if (periodStart is null || periodEnd is null)
        {
            (periodStart, periodEnd) = NewsletterPdfAnalyzer.ExtractPeriodFromText(
                Path.GetFileNameWithoutExtension(originalFileName).Replace('_', ' ').Replace('-', ' '));
        }

        string? suggestedLabel = null;
        string? suggestedTitle = null;
        if (periodStart is { } start && periodEnd is { } end)
        {
            suggestedLabel = NewsletterPdfAnalyzer.FormatPeriodLabel(start, end);
            suggestedTitle = $"Gemeindebrief {suggestedLabel}";
        }

        // 2. Render first page preview image (PNG) and register as media asset
        string? previewImageUrl = null;
        var baseStem = Path.GetFileNameWithoutExtension(pdfAsset.FileName);
        var previewFileName = NewsletterPdfAnalyzer.GenerateFirstPagePreviewPng(fullPdfPath, uploadsRootPath, baseStem);
        if (!string.IsNullOrWhiteSpace(previewFileName))
        {
            var previewFullPath = Path.Combine(uploadsRootPath, previewFileName);
            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            db.CmsMediaAssets.Add(new CmsMediaAsset
            {
                FileName = previewFileName,
                OriginalName = $"{Path.GetFileNameWithoutExtension(originalFileName)}-vorschau.png",
                ContentType = "image/png",
                SizeBytes = new FileInfo(previewFullPath).Length,
                Category = "Gemeindebrief-Vorschau",
                AltText = suggestedTitle ?? "Gemeindebrief Titelseite",
                UploadedAtUtc = DateTime.UtcNow,
                UploadedByUserId = uploaderUserId
            });
            await db.SaveChangesAsync(ct);
            previewImageUrl = $"/medien/{previewFileName}";
        }

        var analysis = new NewsletterPdfAnalysisResult(
            periodStart,
            periodEnd,
            suggestedTitle,
            suggestedLabel,
            previewImageUrl);

        return (pdfAsset, analysis);
    }

    public async Task<(CmsNewsletterIssue Issue, int RemovedExpiredCount)> SaveNewsletterIssueAsync(
        int? id,
        string title,
        string issueLabel,
        string? summary,
        string pdfUrl,
        DateOnly publishedDate,
        bool isPublished,
        bool canEditCms,
        DateOnly? periodStart = null,
        DateOnly? periodEnd = null,
        string? previewImageUrl = null,
        string? uploadsRootPath = null,
        int? retentionMonthsOverride = null,
        DateOnly? todayOverride = null,
        CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(pdfUrl))
        {
            throw new ArgumentException("Bitte Titel und PDF-Link angeben.");
        }

        if (periodStart.HasValue && periodEnd.HasValue && periodEnd.Value < periodStart.Value)
        {
            throw new ArgumentException("Das Enddatum des Gemeindebriefs darf nicht vor dem Startdatum liegen.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        CmsNewsletterIssue issue;
        if (id.HasValue)
        {
            issue = await db.CmsNewsletterIssues.FindAsync([id.Value], ct)
                ?? throw new InvalidOperationException("Ausgabe nicht gefunden.");
        }
        else
        {
            issue = new CmsNewsletterIssue();
            db.CmsNewsletterIssues.Add(issue);
        }

        var defaultLabel = periodStart.HasValue && periodEnd.HasValue
            ? NewsletterPdfAnalyzer.FormatPeriodLabel(periodStart.Value, periodEnd.Value)
            : publishedDate.ToString("MM/yyyy");

        issue.Title = title.Trim();
        issue.IssueLabel = string.IsNullOrWhiteSpace(issueLabel) ? defaultLabel : issueLabel.Trim();
        issue.Summary = TrimOrNull(summary);
        issue.PdfUrl = pdfUrl.Trim();
        issue.PreviewImageUrl = TrimOrNull(previewImageUrl);
        issue.PeriodStart = periodStart;
        issue.PeriodEnd = periodEnd;
        issue.PublishedDate = publishedDate;
        issue.IsPublished = isPublished;

        await db.SaveChangesAsync(ct);

        var retentionMonths = retentionMonthsOverride is > 0 ? retentionMonthsOverride.Value : GetNewsletterRetentionMonths();
        var today = todayOverride ?? DateOnly.FromDateTime(DateTime.Today);
        var cutoff = today.AddMonths(-retentionMonths);

        var allIssues = await db.CmsNewsletterIssues.ToListAsync(ct);
        var expired = allIssues
            .Where(i => i.Id != issue.Id && (i.PeriodEnd ?? i.PublishedDate) < cutoff)
            .ToList();

        var removedCount = 0;
        if (expired.Count > 0)
        {
            var remainingUrls = allIssues
                .Where(i => !expired.Contains(i))
                .SelectMany(i => new[] { i.PdfUrl, i.PreviewImageUrl })
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var filesToCleanup = expired
                .SelectMany(i => new[] { i.PdfUrl, i.PreviewImageUrl })
                .Where(u => !string.IsNullOrWhiteSpace(u) && !remainingUrls.Contains(u!))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            db.CmsNewsletterIssues.RemoveRange(expired);
            removedCount = expired.Count;

            foreach (var mediaUrl in filesToCleanup)
            {
                await TryRemoveUploadedMediaByUrlAsync(db, mediaUrl!, uploadsRootPath, ct);
            }

            await db.SaveChangesAsync(ct);
        }

        return (issue, removedCount);
    }

    public async Task DeleteNewsletterIssueAsync(int id, bool canEditCms, string? uploadsRootPath = null, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var issue = await db.CmsNewsletterIssues.FindAsync([id], ct);
        if (issue is null) return;

        var urls = new[] { issue.PdfUrl, issue.PreviewImageUrl }
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        db.CmsNewsletterIssues.Remove(issue);
        await db.SaveChangesAsync(ct);

        if (urls.Count > 0)
        {
            var stillReferenced = await db.CmsNewsletterIssues
                .AsNoTracking()
                .Select(i => new { i.PdfUrl, i.PreviewImageUrl })
                .ToListAsync(ct);
            var activeSet = stillReferenced
                .SelectMany(x => new[] { x.PdfUrl, x.PreviewImageUrl })
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var url in urls)
            {
                if (!activeSet.Contains(url!))
                {
                    await TryRemoveUploadedMediaByUrlAsync(db, url!, uploadsRootPath, ct);
                }
            }
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task TryRemoveUploadedMediaByUrlAsync(
        ApplicationDbContext db,
        string mediaUrl,
        string? uploadsRootPath,
        CancellationToken ct)
    {
        const string prefix = "/medien/";
        if (!mediaUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var fileName = Path.GetFileName(mediaUrl[prefix.Length..]);
        if (string.IsNullOrWhiteSpace(fileName)) return;

        var asset = await db.CmsMediaAssets.FirstOrDefaultAsync(a => a.FileName == fileName, ct);
        if (asset is not null)
        {
            db.CmsMediaAssets.Remove(asset);
        }

        if (!string.IsNullOrWhiteSpace(uploadsRootPath))
        {
            var fullPath = Path.Combine(uploadsRootPath, fileName);
            if (File.Exists(fullPath))
            {
                try { File.Delete(fullPath); } catch { /* ignore file lock */ }
            }
        }
    }

    public async Task<CmsContactPerson> SaveContactAsync(
        int? id,
        string name,
        string roleTitle,
        string department,
        string? phone,
        string? email,
        string? officeHours,
        string? address,
        int sortOrder,
        bool canEditCms,
        string? photoUrl = null,
        CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Bitte einen Namen angeben.");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        CmsContactPerson contact;
        if (id.HasValue)
        {
            contact = await db.CmsContacts.FindAsync([id.Value], ct)
                ?? throw new InvalidOperationException("Kontakt nicht gefunden.");
        }
        else
        {
            contact = new CmsContactPerson();
            db.CmsContacts.Add(contact);
        }

        contact.Name = name.Trim();
        contact.RoleTitle = roleTitle.Trim();
        contact.Department = string.IsNullOrWhiteSpace(department) ? "Pfarramt" : department.Trim();
        contact.Phone = TrimOrNull(phone);
        contact.Email = TrimOrNull(email);
        contact.OfficeHours = TrimOrNull(officeHours);
        contact.Address = TrimOrNull(address);
        contact.PhotoUrl = TrimOrNull(photoUrl);
        contact.SortOrder = sortOrder;

        await db.SaveChangesAsync(ct);
        return contact;
    }

    public async Task DeleteContactAsync(int id, bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var contact = await db.CmsContacts.FindAsync([id], ct);
        if (contact is null) return;
        db.CmsContacts.Remove(contact);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CmsMediaAsset>> GetAllMediaAsync(bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.CmsMediaAssets.AsNoTracking().OrderByDescending(m => m.UploadedAtUtc).ToListAsync(ct);
    }

    public async Task<CmsMediaAsset> SaveMediaUploadAsync(
        Stream fileStream,
        string originalFileName,
        string contentType,
        string category,
        string? altText,
        string uploadsRootPath,
        string? uploaderUserId,
        bool canEditCms,
        CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        var ext = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!AllowedMediaExtensions.Contains(ext))
        {
            throw new InvalidOperationException($"Dateityp „{ext}“ wird nicht unterstützt. Erlaubt sind Bilder (.jpg, .png, .webp, .svg), PDFs (.pdf) und Audio (.mp3, .m4a).");
        }

        Directory.CreateDirectory(uploadsRootPath);
        var safeStem = Slugify(Path.GetFileNameWithoutExtension(originalFileName));
        var uniqueName = $"{safeStem}-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}{ext}";
        var fullPath = Path.Combine(uploadsRootPath, uniqueName);

        long totalBytes;
        await using (var target = File.Create(fullPath))
        {
            await fileStream.CopyToAsync(target, ct);
            totalBytes = target.Length;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var asset = new CmsMediaAsset
        {
            FileName = uniqueName,
            OriginalName = Path.GetFileName(originalFileName),
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
            SizeBytes = totalBytes,
            Category = string.IsNullOrWhiteSpace(category) ? "Allgemein" : category.Trim(),
            AltText = TrimOrNull(altText),
            UploadedAtUtc = DateTime.UtcNow,
            UploadedByUserId = uploaderUserId
        };
        db.CmsMediaAssets.Add(asset);
        await db.SaveChangesAsync(ct);
        return asset;
    }

    public async Task DeleteMediaAsync(int id, string uploadsRootPath, bool canEditCms, CancellationToken ct = default)
    {
        EnsureEditor(canEditCms);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var asset = await db.CmsMediaAssets.FindAsync([id], ct);
        if (asset is null) return;

        var fullPath = Path.Combine(uploadsRootPath, Path.GetFileName(asset.FileName));
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        db.CmsMediaAssets.Remove(asset);
        await db.SaveChangesAsync(ct);
    }

    private static void EnsureEditor(bool canEditCms)
    {
        if (!canEditCms)
        {
            throw new UnauthorizedAccessException("Für CMS-Änderungen ist die Rolle Redakteur oder Admin erforderlich.");
        }
    }

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Slugify(string title)
    {
        var lower = title.Trim().ToLowerInvariant()
            .Replace("ä", "ae")
            .Replace("ö", "oe")
            .Replace("ü", "ue")
            .Replace("ß", "ss");
        var cleaned = NonAlphaNumRegex().Replace(lower, "-").Trim('-');
        return string.IsNullOrWhiteSpace(cleaned) ? "seite" : cleaned;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphaNumRegex();
}
