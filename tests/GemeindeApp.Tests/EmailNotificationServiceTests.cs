using GemeindeApp.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GemeindeApp.Tests;

public class EmailNotificationServiceTests
{
    [Fact]
    public async Task SendEmail_WithoutSmtp_SavesToOutboxWithActionLink()
    {
        using var factory = new TestDbFactory();
        var config = new ConfigurationBuilder().Build();
        var svc = new EmailNotificationService(factory, config, NullLogger<EmailNotificationService>.Instance);

        var entry = await svc.SendEmailAsync(
            "  mitglied@kirche.de ",
            "Test-Betreff",
            "<p>Hallo</p>",
            actionUrl: "/tickets/12",
            actionLabel: "Öffnen");

        Assert.Equal("mitglied@kirche.de", entry.ToEmail);
        Assert.False(entry.DeliveredViaSmtp);
        Assert.Equal("/tickets/12", entry.ActionUrl);

        await using var db = await factory.CreateDbContextAsync();
        Assert.Equal(1, await db.OutboxEmails.CountAsync());
    }

    [Fact]
    public async Task SendEmail_WithUnreachableSmtp_FallsBackGracefullyToOutbox()
    {
        using var factory = new TestDbFactory();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Smtp:Host"] = "127.0.0.1",
                ["Smtp:Port"] = "1"
            })
            .Build();
        var svc = new EmailNotificationService(factory, config, NullLogger<EmailNotificationService>.Instance);

        var entry = await svc.SendEmailAsync("fallback@kirche.de", "Fallback-Test", "<p>Body</p>");

        Assert.False(entry.DeliveredViaSmtp);
        await using var db = await factory.CreateDbContextAsync();
        Assert.True(await db.OutboxEmails.AnyAsync(e => e.ToEmail == "fallback@kirche.de"));
    }
}
