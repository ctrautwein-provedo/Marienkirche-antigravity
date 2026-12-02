using System.Text;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Infrastructure.Realtime;
using GemeindeApp.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GemeindeApp.Tests;

public class NewsletterTests
{
    [Fact]
    public void ExtractPeriodFromText_ExactExampleHeader_ReturnsDec2026ToFeb2027()
    {
        const string headerText = """
            Gemeindebrief
            Nachrichten der Ev.- Luth. Marienkirchgemeinde
            zu Leipzig-Stötteritz
            Dezember 2026 | Januar 2027 | Februar 2027
            """;

        var (start, end) = NewsletterPdfAnalyzer.ExtractPeriodFromText(headerText);

        Assert.Equal(new DateOnly(2026, 12, 1), start);
        Assert.Equal(new DateOnly(2027, 2, 28), end);
        Assert.Equal("Dezember 2026 – Februar 2027", NewsletterPdfAnalyzer.FormatPeriodLabel(start!.Value, end!.Value));
    }

    [Theory]
    [InlineData("März | April | Mai 2027", 2027, 3, 1, 2027, 5, 31)]
    [InlineData("Dezember | Januar | Februar 2027", 2026, 12, 1, 2027, 2, 28)]
    [InlineData("Juni – August 2027", 2027, 6, 1, 2027, 8, 31)]
    [InlineData("12/2026 - 02/2027", 2026, 12, 1, 2027, 2, 28)]
    public void ExtractPeriodFromText_HandlesCommonGermanNewsletterFormats(
        string text, int sy, int sm, int sd, int ey, int em, int ed)
    {
        var (start, end) = NewsletterPdfAnalyzer.ExtractPeriodFromText(text);

        Assert.Equal(new DateOnly(sy, sm, sd), start);
        Assert.Equal(new DateOnly(ey, em, ed), end);
    }

    [Fact]
    public async Task UploadAndAnalyzeNewsletterPdfAsync_ExtractsPeriodAndGeneratesRealPngPreview()
    {
        using var factory = new TestDbFactory();
        var editor = await factory.CreateUserAsync("u-editor", "editor@test.de", "Redakteur");
        var svc = new CmsService(factory, new EmailNotificationService(factory, new ConfigurationBuilder().Build(), NullLogger<EmailNotificationService>.Instance), new ParishLiveNotifier());

        var tempDir = Path.Combine(Path.GetTempPath(), $"gb-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var pdfBytes = BuildMinimalValidPdf("Gemeindebrief", "Dezember 2026 | Januar 2027 | Februar 2027");
            await using var ms = new MemoryStream(pdfBytes);

            var (pdfAsset, analysis) = await svc.UploadAndAnalyzeNewsletterPdfAsync(
                ms, "gemeindebrief-2026-12.pdf", "application/pdf", null, tempDir, editor.Id, canEditCms: true);

            Assert.EndsWith(".pdf", pdfAsset.FileName);
            Assert.Equal(new DateOnly(2026, 12, 1), analysis.PeriodStart);
            Assert.Equal(new DateOnly(2027, 2, 28), analysis.PeriodEnd);
            Assert.Equal("Gemeindebrief Dezember 2026 – Februar 2027", analysis.SuggestedTitle);
            Assert.Equal("Dezember 2026 – Februar 2027", analysis.SuggestedIssueLabel);

            Assert.False(string.IsNullOrWhiteSpace(analysis.PreviewImageUrl));
            Assert.StartsWith("/medien/", analysis.PreviewImageUrl!);
            Assert.EndsWith("-preview.png", analysis.PreviewImageUrl!);

            var previewFile = Path.Combine(tempDir, Path.GetFileName(analysis.PreviewImageUrl!));
            Assert.True(File.Exists(previewFile), "Preview PNG should exist on disk");
            var pngHeader = await File.ReadAllBytesAsync(previewFile);
            Assert.True(pngHeader.Length > 100);
            Assert.Equal(0x89, pngHeader[0]);
            Assert.Equal((byte)'P', pngHeader[1]);
            Assert.Equal((byte)'N', pngHeader[2]);
            Assert.Equal((byte)'G', pngHeader[3]);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task SaveNewsletterIssueAsync_RemovesIssuesOlderThanConfiguredRetentionAndDeletesFiles()
    {
        using var factory = new TestDbFactory();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Newsletter:RetentionMonths"] = "12"
            })
            .Build();
        var svc = new CmsService(factory, new EmailNotificationService(factory, config, NullLogger<EmailNotificationService>.Instance), new ParishLiveNotifier(), config);
        Assert.Equal(12, svc.GetNewsletterRetentionMonths());

        var tempDir = Path.Combine(Path.GetTempPath(), $"gb-ret-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var oldPdfPath = Path.Combine(tempDir, "old-issue.pdf");
            var oldPreviewPath = Path.Combine(tempDir, "old-issue-preview.png");
            await File.WriteAllBytesAsync(oldPdfPath, [1, 2, 3]);
            await File.WriteAllBytesAsync(oldPreviewPath, [4, 5, 6]);

            var today = new DateOnly(2026, 12, 2);

            // 1. Seed an old issue (ended 14 months ago)
            await svc.SaveNewsletterIssueAsync(
                id: null,
                title: "Alter Gemeindebrief 2025",
                issueLabel: "Juli 2025 – September 2025",
                summary: null,
                pdfUrl: "/medien/old-issue.pdf",
                publishedDate: new DateOnly(2025, 7, 1),
                isPublished: true,
                canEditCms: true,
                periodStart: new DateOnly(2025, 7, 1),
                periodEnd: new DateOnly(2025, 9, 30),
                previewImageUrl: "/medien/old-issue-preview.png",
                uploadsRootPath: tempDir,
                todayOverride: new DateOnly(2025, 7, 1));

            // 2. Seed a recent issue (ended 1 month ago)
            await svc.SaveNewsletterIssueAsync(
                id: null,
                title: "Herbst 2026",
                issueLabel: "September 2026 – November 2026",
                summary: null,
                pdfUrl: "/medien/recent-issue.pdf",
                publishedDate: new DateOnly(2026, 9, 1),
                isPublished: true,
                canEditCms: true,
                periodStart: new DateOnly(2026, 9, 1),
                periodEnd: new DateOnly(2026, 11, 30),
                uploadsRootPath: tempDir,
                todayOverride: new DateOnly(2026, 9, 1));

            // 3. Save a new issue on 2026-12-02 -> triggers retention cleanup (> 12 months)
            var (saved, removedCount) = await svc.SaveNewsletterIssueAsync(
                id: null,
                title: "Gemeindebrief Dezember 2026 – Februar 2027",
                issueLabel: "Dezember 2026 – Februar 2027",
                summary: null,
                pdfUrl: "/medien/new-issue.pdf",
                publishedDate: today,
                isPublished: true,
                canEditCms: true,
                periodStart: new DateOnly(2026, 12, 1),
                periodEnd: new DateOnly(2027, 2, 28),
                uploadsRootPath: tempDir,
                todayOverride: today);

            Assert.Equal(1, removedCount);
            Assert.False(File.Exists(oldPdfPath));
            Assert.False(File.Exists(oldPreviewPath));

            var remaining = await svc.GetPublishedNewsletterIssuesAsync();
            Assert.Equal(2, remaining.Count);
            Assert.Equal(saved.Id, remaining[0].Id);
            Assert.DoesNotContain(remaining, i => i.Title.Contains("2025"));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task CmsSchemaUpgrader_AddsNewsletterPeriodAndPreviewColumnsToExistingDatabase()
    {
        using var factory = new TestDbFactory();
        await using var db = await factory.CreateDbContextAsync();

        // Simulate legacy CmsNewsletterIssues table without PreviewImageUrl / PeriodStart / PeriodEnd
        await db.Database.ExecuteSqlRawAsync("""
            DROP TABLE "CmsNewsletterIssues";
            CREATE TABLE "CmsNewsletterIssues" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_CmsNewsletterIssues" PRIMARY KEY AUTOINCREMENT,
                "Title" TEXT NOT NULL,
                "IssueLabel" TEXT NOT NULL,
                "Summary" TEXT NULL,
                "PdfUrl" TEXT NOT NULL,
                "PublishedDate" TEXT NOT NULL,
                "IsPublished" INTEGER NOT NULL
            );
            """);

        await CmsSchemaUpgrader.EnsureCmsTablesAsync(db);

        // Querying CmsNewsletterIssues via EF must now succeed with PeriodStart/PeriodEnd/PreviewImageUrl
        var list = await db.CmsNewsletterIssues.AsNoTracking().ToListAsync();
        Assert.Empty(list);
    }

    private static byte[] BuildMinimalValidPdf(string line1, string line2)
    {
        var sb = new StringBuilder();
        var offsets = new List<int>();

        sb.Append("%PDF-1.4\n");

        void AddObj(int num, string body)
        {
            offsets.Add(Encoding.ASCII.GetByteCount(sb.ToString()));
            sb.Append($"{num} 0 obj\n{body}\nendobj\n");
        }

        var streamContent = $"BT /F1 18 Tf 50 760 Td ({line1}) Tj 0 -30 Td /F1 14 Tf ({line2}) Tj ET";
        AddObj(1, "<< /Type /Catalog /Pages 2 0 R >>");
        AddObj(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        AddObj(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>");
        AddObj(4, $"<< /Length {Encoding.ASCII.GetByteCount(streamContent)} >>\nstream\n{streamContent}\nendstream");
        AddObj(5, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");

        var xrefOffset = Encoding.ASCII.GetByteCount(sb.ToString());
        sb.Append($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var off in offsets)
        {
            sb.Append($"{off:D10} 00000 n \n");
        }
        sb.Append($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(sb.ToString());
    }
}
