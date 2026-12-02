namespace GemeindeApp.Core.Entities;

public class WikiPage
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = "Allgemein";
    public string MarkdownContent { get; set; } = string.Empty;
    public int? GroupId { get; set; }
    public ParishGroup? Group { get; set; }
    public bool IsKirchenvorstandOnly { get; set; }
    public bool EnableBuffetList { get; set; }
    public string? BuffetTitle { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? UpdatedByUserId { get; set; }
    public ApplicationUser? UpdatedByUser { get; set; }

    public ICollection<WikiRevision> Revisions { get; set; } = new List<WikiRevision>();
    public ICollection<WikiBuffetItem> BuffetItems { get; set; } = new List<WikiBuffetItem>();
}

public class WikiRevision
{
    public int Id { get; set; }
    public int WikiPageId { get; set; }
    public WikiPage WikiPage { get; set; } = null!;
    public string MarkdownContent { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public DateTime EditedAt { get; set; } = DateTime.UtcNow;
    public string? EditedByUserId { get; set; }
    public ApplicationUser? EditedByUser { get; set; }
}

public class WikiBuffetItem
{
    public int Id { get; set; }
    public int WikiPageId { get; set; }
    public WikiPage WikiPage { get; set; } = null!;
    public string ItemName { get; set; } = string.Empty;
    public int NeededCount { get; set; } = 1;
    public string? ClaimedByUserId { get; set; }
    public ApplicationUser? ClaimedByUser { get; set; }
    public string? ClaimedByDisplayName { get; set; }
    public string? DietaryOrHelperNote { get; set; }
    public int SortOrder { get; set; }
}
