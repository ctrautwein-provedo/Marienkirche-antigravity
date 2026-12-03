using System.Text.RegularExpressions;
using Markdig;

namespace GemeindeApp.Web.Services;

/// <summary>
/// Central XSS-hardened Markdown-to-HTML renderer for the CMS and public website.
/// - Disables raw HTML (blocks &lt;script&gt;, &lt;iframe&gt;, inline event handlers)
/// - Enables GFM + EmphasisExtras (++underline++ -&gt; &lt;ins&gt;, ~~strike~~ -&gt; &lt;del&gt;)
/// - Enforces strict URL allowlist (blocks javascript:, vbscript:, data:)
/// - Opens external links (http/https) in a new tab with rel="noopener noreferrer", keeping internal links in the same tab.
/// </summary>
public static partial class SafeMarkdownRenderer
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .UseEmphasisExtras()
        .DisableHtml()
        .Build();

    public static string ToSafeHtml(string? markdown, string emptyFallbackHtml = "")
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return emptyFallbackHtml;
        }

        var html = Markdown.ToHtml(markdown, Pipeline);

        // Sanitize <a href="..."> and add target="_blank" rel="noopener noreferrer" for external links
        html = AnchorHrefRegex().Replace(html, match =>
        {
            var beforeHref = match.Groups["before"].Value;
            var rawUrl = match.Groups["url"].Value.Trim();
            var afterHref = match.Groups["after"].Value;

            if (!IsAllowedLinkUrl(rawUrl))
            {
                return $"<a{beforeHref}href=\"#\"{afterHref}>";
            }

            if (IsExternalHttpUrl(rawUrl))
            {
                var cleanedBefore = TargetOrRelAttrRegex().Replace(beforeHref, "");
                var cleanedAfter = TargetOrRelAttrRegex().Replace(afterHref, "");
                return $"<a{cleanedBefore}href=\"{rawUrl}\"{cleanedAfter} target=\"_blank\" rel=\"noopener noreferrer\">";
            }

            return match.Value;
        });

        // Sanitize <img src="..."> (block javascript:/data: image sources)
        html = ImageSrcRegex().Replace(html, match =>
        {
            var rawUrl = match.Groups["url"].Value.Trim();
            if (!IsAllowedImageUrl(rawUrl))
            {
                return string.Empty;
            }
            return match.Value;
        });

        return html;
    }

    public static bool IsAllowedLinkUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        var decoded = System.Net.WebUtility.HtmlDecode(url).Trim();
        if (decoded.StartsWith('/') && !decoded.StartsWith("//", StringComparison.Ordinal)) return true;
        if (decoded.StartsWith('#')) return true;
        if (decoded.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return true;
        if (decoded.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return true;
        if (decoded.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) return true;
        if (decoded.StartsWith("tel:", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public static bool IsAllowedImageUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        var decoded = System.Net.WebUtility.HtmlDecode(url).Trim();
        if (decoded.StartsWith('/') && !decoded.StartsWith("//", StringComparison.Ordinal)) return true;
        if (decoded.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return true;
        if (decoded.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static bool IsExternalHttpUrl(string url) =>
        url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"<a(?<before>[^>]*?\s)href=""(?<url>[^""]*)""(?<after>[^>]*)>", RegexOptions.IgnoreCase)]
    private static partial Regex AnchorHrefRegex();

    [GeneratedRegex(@"<img(?<before>[^>]*?\s)src=""(?<url>[^""]*)""(?<after>[^>]*)>", RegexOptions.IgnoreCase)]
    private static partial Regex ImageSrcRegex();

    [GeneratedRegex(@"\s+(?:target|rel)=""[^""]*""", RegexOptions.IgnoreCase)]
    private static partial Regex TargetOrRelAttrRegex();
}
