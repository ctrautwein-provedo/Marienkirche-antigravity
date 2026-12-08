using GemeindeApp.Web.Services;
using Xunit;

namespace GemeindeApp.ArchitectureTests;

public class SafeMarkdownRendererTests
{
    [Fact]
    public void EmptyOrWhitespace_ReturnsFallbackHtml()
    {
        Assert.Equal("", SafeMarkdownRenderer.ToSafeHtml(null));
        Assert.Equal("", SafeMarkdownRenderer.ToSafeHtml("   "));
        Assert.Equal("<p>Leer</p>", SafeMarkdownRenderer.ToSafeHtml("  ", "<p>Leer</p>"));
    }

    [Fact]
    public void RawHtmlAndScriptInjection_AreEscapedAndNeutralized()
    {
        var input = "Hallo <script>alert('xss')</script> und <iframe src=\"https://evil.example\"></iframe> sowie <img src=x onerror=alert(1)>";
        var html = SafeMarkdownRenderer.ToSafeHtml(input);

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<iframe", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;img ", html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("JAVASCRIPT:alert(1)")]
    [InlineData("vbscript:msgbox(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("//evil.example/phish")]
    public void DangerousLinkUrls_AreBlocked(string dangerousUrl)
    {
        Assert.False(SafeMarkdownRenderer.IsAllowedLinkUrl(dangerousUrl));

        var html = SafeMarkdownRenderer.ToSafeHtml($"[Klick]({dangerousUrl})");
        Assert.DoesNotContain("javascript:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("vbscript:", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("data:text/html", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("href=\"#\"", html);
    }

    [Fact]
    public void DangerousImageUrls_AreStripped()
    {
        Assert.False(SafeMarkdownRenderer.IsAllowedImageUrl("javascript:alert(1)"));
        Assert.False(SafeMarkdownRenderer.IsAllowedImageUrl("data:image/png;base64,iVBORw0KGgo="));
        Assert.False(SafeMarkdownRenderer.IsAllowedImageUrl("//evil.example/img.png"));

        var html = SafeMarkdownRenderer.ToSafeHtml("Vorher ![x](data:image/png;base64,AAAA) Nachher");
        Assert.DoesNotContain("<img", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Vorher", html);
        Assert.Contains("Nachher", html);
    }

    [Fact]
    public void ExternalLinksOpenInNewTabWithNoopener_InternalLinksStayInSameTab()
    {
        var md = "[Extern](https://marienkirche-leipzig.de) · [Intern](/kontakt) · [Mail](mailto:info@kirche.de) · [Anker](#top)";
        var html = SafeMarkdownRenderer.ToSafeHtml(md);

        Assert.Contains("href=\"https://marienkirche-leipzig.de\"", html);
        Assert.Contains("target=\"_blank\" rel=\"noopener noreferrer\"", html);
        Assert.Contains("<a href=\"/kontakt\">Intern</a>", html);
        Assert.Contains("<a href=\"mailto:info@kirche.de\">Mail</a>", html);
        Assert.Contains("<a href=\"#top\">Anker</a>", html);
    }

    [Fact]
    public void WysiwygFormattingExtensions_RenderUnderlineStrikethroughAndHeadings()
    {
        var md = "## Überschrift\n\n**Fett**, *Kursiv*, ++Unterstrichen++ und ~~Durchgestrichen~~.";
        var html = SafeMarkdownRenderer.ToSafeHtml(md);

        Assert.Contains("<h2", html);
        Assert.Contains("<strong>Fett</strong>", html);
        Assert.Contains("<em>Kursiv</em>", html);
        Assert.Contains("<ins>Unterstrichen</ins>", html);
        Assert.Contains("<del>Durchgestrichen</del>", html);
    }
}
