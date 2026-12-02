using System.Globalization;
using System.Text.RegularExpressions;
using PDFtoImage;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace GemeindeApp.Infrastructure.Services;

public sealed record NewsletterPdfAnalysisResult(
    DateOnly? PeriodStart,
    DateOnly? PeriodEnd,
    string? SuggestedTitle,
    string? SuggestedIssueLabel,
    string? PreviewImageUrl);

public static partial class NewsletterPdfAnalyzer
{
    private static readonly CultureInfo GermanCulture = CultureInfo.GetCultureInfo("de-DE");

    private static readonly Dictionary<string, int> MonthMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["januar"] = 1, ["jan"] = 1,
        ["februar"] = 2, ["feb"] = 2,
        ["märz"] = 3, ["maerz"] = 3, ["mär"] = 3, ["mrz"] = 3,
        ["april"] = 4, ["apr"] = 4,
        ["mai"] = 5,
        ["juni"] = 6, ["jun"] = 6,
        ["juli"] = 7, ["jul"] = 7,
        ["august"] = 8, ["aug"] = 8,
        ["september"] = 9, ["sept"] = 9, ["sep"] = 9,
        ["oktober"] = 10, ["okt"] = 10,
        ["november"] = 11, ["nov"] = 11,
        ["dezember"] = 12, ["dez"] = 12
    };

    public static string ExtractFirstPageText(string pdfFilePath)
    {
        using var document = PdfDocument.Open(pdfFilePath);
        if (document.NumberOfPages < 1)
        {
            return string.Empty;
        }

        var page = document.GetPage(1);
        var text = ContentOrderTextExtractor.GetText(page);
        return string.IsNullOrWhiteSpace(text) ? page.Text : text;
    }

    public static (DateOnly? Start, DateOnly? End) ExtractPeriodFromText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, null);
        }

        // Normalize whitespace and common separators
        var normalized = text.Replace('\u00A0', ' ');

        // 1. Try German month names (e.g. "Dezember 2026 | Januar 2027 | Februar 2027", "März – Mai 2027", "März | April | Mai 2027")
        var matches = MonthTokenRegex().Matches(normalized);
        if (matches.Count > 0)
        {
            var bestRun = FindBestMonthRun(normalized, matches);
            if (bestRun.Count > 0)
            {
                var resolved = ResolveYears(bestRun);
                if (resolved.Count > 0)
                {
                    var first = resolved[0];
                    var last = resolved[^1];
                    var start = new DateOnly(first.Year, first.Month, 1);
                    var end = new DateOnly(last.Year, last.Month, DateTime.DaysInMonth(last.Year, last.Month));
                    if (end >= start)
                    {
                        return (start, end);
                    }
                }
            }
        }

        // 2. Fallback: numeric month/year range like "12/2026 - 02/2027" or "12.2026 bis 02.2027"
        var numericMatch = NumericMonthRangeRegex().Match(normalized);
        if (numericMatch.Success
            && int.TryParse(numericMatch.Groups["m1"].Value, out var m1) && m1 is >= 1 and <= 12
            && int.TryParse(numericMatch.Groups["y1"].Value, out var y1)
            && int.TryParse(numericMatch.Groups["m2"].Value, out var m2) && m2 is >= 1 and <= 12
            && int.TryParse(numericMatch.Groups["y2"].Value, out var y2))
        {
            var start = new DateOnly(y1, m1, 1);
            var end = new DateOnly(y2, m2, DateTime.DaysInMonth(y2, m2));
            if (end >= start)
            {
                return (start, end);
            }
        }

        return (null, null);
    }

    public static string FormatPeriodLabel(DateOnly start, DateOnly end)
    {
        var startText = start.ToString("MMMM yyyy", GermanCulture);
        var endText = end.ToString("MMMM yyyy", GermanCulture);
        return string.Equals(startText, endText, StringComparison.OrdinalIgnoreCase)
            ? startText
            : $"{startText} – {endText}";
    }

    public static string? GenerateFirstPagePreviewPng(string pdfFilePath, string outputDirectory, string baseFileStem)
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);
            var previewFileName = $"{baseFileStem}-preview.png";
            var outputPath = Path.Combine(outputDirectory, previewFileName);

            if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
            {
                return null;
            }

            using var pdfStream = File.OpenRead(pdfFilePath);
            Conversion.SavePng(outputPath, pdfStream, page: 0, options: new RenderOptions(Width: 480));

            return File.Exists(outputPath) && new FileInfo(outputPath).Length > 0
                ? previewFileName
                : null;
        }
        catch
        {
            return null;
        }
    }

    private sealed record RawMonthToken(int Month, int? Year, int Index, int EndIndex);
    private sealed record ResolvedMonth(int Month, int Year);

    private static List<RawMonthToken> FindBestMonthRun(string text, MatchCollection matches)
    {
        var tokens = new List<RawMonthToken>(matches.Count);
        foreach (Match m in matches)
        {
            var monthKey = m.Groups["month"].Value.TrimEnd('.');
            if (!MonthMap.TryGetValue(monthKey, out var month)) continue;
            int? year = m.Groups["year"].Success && int.TryParse(m.Groups["year"].Value, out var y) ? y : null;
            tokens.Add(new RawMonthToken(month, year, m.Index, m.Index + m.Length));
        }

        if (tokens.Count == 0) return [];

        // Group adjacent month tokens separated only by short delimiters (|, -, –, /, ,, bis, und, &, whitespace)
        var runs = new List<List<RawMonthToken>>();
        var current = new List<RawMonthToken> { tokens[0] };

        for (var i = 1; i < tokens.Count; i++)
        {
            var prev = tokens[i - 1];
            var next = tokens[i];
            var gap = text[prev.EndIndex..next.Index];
            if (gap.Length <= 16 && SeparatorGapRegex().IsMatch(gap))
            {
                current.Add(next);
            }
            else
            {
                runs.Add(current);
                current = [next];
            }
        }
        runs.Add(current);

        // Prefer a run that has at least one explicit year and multiple months; otherwise the first run with a year
        return runs
            .Where(r => r.Any(t => t.Year.HasValue))
            .OrderByDescending(r => r.Count)
            .FirstOrDefault()
            ?? [];
    }

    private static List<ResolvedMonth> ResolveYears(List<RawMonthToken> run)
    {
        var years = new int?[run.Count];
        for (var i = 0; i < run.Count; i++)
        {
            years[i] = run[i].Year;
        }

        // Propagate backwards from known years (handles "Dezember | Januar | Februar 2027" -> 2026, 2027, 2027)
        for (var i = run.Count - 2; i >= 0; i--)
        {
            if (years[i] is null && years[i + 1] is { } nextYear)
            {
                years[i] = run[i].Month > run[i + 1].Month ? nextYear - 1 : nextYear;
            }
        }

        // Propagate forwards for any remaining trailing tokens (handles "Dezember 2026 | Januar" -> 2026, 2027)
        for (var i = 1; i < run.Count; i++)
        {
            if (years[i] is null && years[i - 1] is { } prevYear)
            {
                years[i] = run[i].Month < run[i - 1].Month ? prevYear + 1 : prevYear;
            }
        }

        var result = new List<ResolvedMonth>(run.Count);
        for (var i = 0; i < run.Count; i++)
        {
            if (years[i] is { } y)
            {
                result.Add(new ResolvedMonth(run[i].Month, y));
            }
        }
        return result;
    }

    [GeneratedRegex(@"\b(?<month>Januar|Jan\.?|Februar|Feb\.?|März|Maerz|Mär\.?|Mrz\.?|April|Apr\.?|Mai|Juni|Jun\.?|Juli|Jul\.?|August|Aug\.?|September|Sept?\.?|Oktober|Okt\.?|November|Nov\.?|Dezember|Dez\.?)(?:\s+(?<year>20\d{2}))?\b", RegexOptions.IgnoreCase)]
    private static partial Regex MonthTokenRegex();

    [GeneratedRegex(@"^[\s\|/\-–—,&\.\+]+(?:(?:bis|und|u\.)[\s\|/\-–—,&\.\+]*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex SeparatorGapRegex();

    [GeneratedRegex(@"\b(?<m1>0?[1-9]|1[0-2])[./](?<y1>20\d{2})\s*(?:[-–—]|bis)\s*(?<m2>0?[1-9]|1[0-2])[./](?<y2>20\d{2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex NumericMonthRangeRegex();
}
