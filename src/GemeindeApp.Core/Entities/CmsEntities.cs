using System.Text.Json;

namespace GemeindeApp.Core.Entities;

public enum CmsBlockType
{
    RichTextAndImage = 0,
    TeaserCards = 1,
    FaqAccordion = 2,
    ContactCards = 3,
    LiveFeed = 4,
    DonationBox = 5,
    DownloadsList = 6,
    CalloutBanner = 7
}

public enum CmsLiveFeedKind
{
    UpcomingWorship = 0,
    UpcomingConcerts = 1,
    PublicEvents = 2,
    GroupsMusic = 3,
    GroupsYouth = 4,
    GroupsCommunityAndCare = 5,
    LatestNews = 6
}

public enum CmsBlockRegion
{
    Main = 0,
    Sidebar = 1
}

public class CmsPage
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string NavTitle { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string? HeroBadge { get; set; }
    public string? HeroImageUrl { get; set; }
    public string? AudienceQuestion { get; set; }
    public string IconEmoji { get; set; } = "⛪";
    public string? PrimaryCtaText { get; set; }
    public string? PrimaryCtaUrl { get; set; }
    public string? SecondaryCtaText { get; set; }
    public string? SecondaryCtaUrl { get; set; }
    public int? ParentPageId { get; set; }
    public CmsPage? ParentPage { get; set; }
    public ICollection<CmsPage> ChildPages { get; set; } = new List<CmsPage>();
    public bool ShowInMainNav { get; set; }
    public bool HasSidebar { get; set; }
    public bool HighlightSidebar { get; set; }
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? UpdatedByUserId { get; set; }
    public ApplicationUser? UpdatedByUser { get; set; }

    public ICollection<CmsBlock> Blocks { get; set; } = new List<CmsBlock>();
}

public class CmsBlock
{
    public int Id { get; set; }
    public int CmsPageId { get; set; }
    public CmsPage CmsPage { get; set; } = null!;
    public CmsBlockType BlockType { get; set; } = CmsBlockType.RichTextAndImage;
    public CmsBlockRegion Region { get; set; } = CmsBlockRegion.Main;
    public string? Heading { get; set; }
    public string? Subheading { get; set; }
    public string? MarkdownBody { get; set; }
    public string? ImageUrl { get; set; }
    public string ImagePosition { get; set; } = "right";
    public string? PayloadJson { get; set; }
    public int SortOrder { get; set; }
    public bool IsVisible { get; set; } = true;
}

public class CmsContactPerson
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string RoleTitle { get; set; } = string.Empty;
    public string Department { get; set; } = "Pfarramt";
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? OfficeHours { get; set; }
    public string? Address { get; set; }
    public string? PhotoUrl { get; set; }
    public int SortOrder { get; set; }
}

public class CmsNewsItem
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string MarkdownContent { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string? PillarSlug { get; set; }
    public string AuthorName { get; set; } = "Pfarramt";
    public DateTime PublishedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAtUtc { get; set; }
    public bool IsPinned { get; set; }
    public bool IsPublished { get; set; } = true;
}

public class CmsNewsletterIssue
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string IssueLabel { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string PdfUrl { get; set; } = string.Empty;
    public string? PreviewImageUrl { get; set; }
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodEnd { get; set; }
    public DateOnly PublishedDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public bool IsPublished { get; set; } = true;
}

public class CmsNewsletterSubscriber
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string ConfirmationToken { get; set; } = string.Empty;
    public string UnsubscribeToken { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ConfirmedAtUtc { get; set; }
}

public class CmsSermon
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string PreacherName { get; set; } = string.Empty;
    public string? BibleReference { get; set; }
    public string? LiturgicalOccasion { get; set; }
    public DateOnly ServiceDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string? Summary { get; set; }
    public string MarkdownContent { get; set; } = string.Empty;
    public string? AudioUrl { get; set; }
    public bool IsPublished { get; set; } = true;
}

public class CmsMediaAsset
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string OriginalName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long SizeBytes { get; set; }
    public string Category { get; set; } = "Allgemein";
    public string? AltText { get; set; }
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
    public string? UploadedByUserId { get; set; }
    public ApplicationUser? UploadedByUser { get; set; }
}

public sealed record FaqItemDto(string Question, string Answer);
public sealed record TeaserCardDto(string Title, string Text, string Url, string? Badge);
public sealed record DonationPayloadDto(string Recipient, string Iban, string? Bic, string Purpose, string? Note);
public sealed record DownloadItemDto(string Title, string Url, string? Description);
public sealed record LiveFeedPayloadDto(CmsLiveFeedKind Kind, int MaxItems = 4);
public sealed record ContactBlockPayloadDto(string? DepartmentFilter);
public sealed record CalloutPayloadDto(string ButtonText, string ButtonUrl);

public static class CmsPayloadSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, JsonOptions);

    public static T DeserializeOrDefault<T>(string? json, T fallback)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return fallback;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions) ?? fallback;
        }
        catch
        {
            return fallback;
        }
    }
}
