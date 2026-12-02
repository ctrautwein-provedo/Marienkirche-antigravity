using System.Net;
using System.Net.Mail;
using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GemeindeApp.Infrastructure.Services;

public sealed class EmailNotificationService
{
    private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailNotificationService> _logger;

    public EmailNotificationService(
        IDbContextFactory<ApplicationDbContext> dbFactory,
        IConfiguration configuration,
        ILogger<EmailNotificationService> logger)
    {
        _dbFactory = dbFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<OutboxEmail> SendEmailAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string? actionUrl = null,
        string? actionLabel = null,
        CancellationToken ct = default)
    {
        var deliveredViaSmtp = false;
        var smtpHost = _configuration["Smtp:Host"];

        if (!string.IsNullOrWhiteSpace(smtpHost))
        {
            try
            {
                var port = int.TryParse(_configuration["Smtp:Port"], out var p) ? p : 587;
                var enableSsl = !bool.TryParse(_configuration["Smtp:EnableSsl"], out var ssl) || ssl;
                var username = _configuration["Smtp:Username"];
                var password = _configuration["Smtp:Password"];
                var fromEmail = _configuration["Smtp:FromEmail"] ?? "noreply@kirchgemeinde.local";
                var fromName = _configuration["Smtp:FromName"] ?? "Kirchgemeinde";

                using var client = new SmtpClient(smtpHost, port)
                {
                    EnableSsl = enableSsl
                };
                if (!string.IsNullOrWhiteSpace(username))
                {
                    client.Credentials = new NetworkCredential(username, password);
                }

                using var msg = new MailMessage
                {
                    From = new MailAddress(fromEmail, fromName),
                    Subject = subject,
                    Body = htmlBody,
                    IsBodyHtml = true
                };
                msg.To.Add(toEmail);
                await client.SendMailAsync(msg, ct);
                deliveredViaSmtp = true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SMTP-Versand an {Email} fehlgeschlagen; E-Mail wird im lokalen Postausgang gespeichert.", toEmail);
            }
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entry = new OutboxEmail
        {
            ToEmail = toEmail.Trim(),
            Subject = subject,
            HtmlBody = htmlBody,
            ActionUrl = actionUrl,
            ActionLabel = actionLabel,
            CreatedAt = DateTime.UtcNow,
            DeliveredViaSmtp = deliveredViaSmtp
        };
        db.OutboxEmails.Add(entry);
        await db.SaveChangesAsync(ct);
        return entry;
    }

    public Task<OutboxEmail> SendDoubleOptInAsync(string toEmail, string displayName, string confirmationUrl, CancellationToken ct = default)
    {
        var safeName = WebUtility.HtmlEncode(displayName);
        var safeUrl = WebUtility.HtmlEncode(confirmationUrl);
        var body = $"""
            <p>Guten Tag {safeName},</p>
            <p>herzlich willkommen im Gemeindeportal! Bitte bestätigen Sie Ihre E-Mail-Adresse über den folgenden Link (Double-Opt-In):</p>
            <p><a href="{safeUrl}">E-Mail-Adresse bestätigen</a></p>
            <p>Falls Sie sich nicht selbst registriert haben, können Sie diese Nachricht ignorieren.</p>
            """;

        return SendEmailAsync(
            toEmail,
            "Bitte bestätigen Sie Ihre Anmeldung im Gemeindeportal",
            body,
            confirmationUrl,
            "E-Mail-Adresse bestätigen",
            ct);
    }

    public Task<OutboxEmail> SendInvitationAsync(string toEmail, string invitedByName, string? groupName, string inviteUrl, CancellationToken ct = default)
    {
        var safeInviter = WebUtility.HtmlEncode(invitedByName);
        var safeUrl = WebUtility.HtmlEncode(inviteUrl);
        var groupPart = string.IsNullOrWhiteSpace(groupName)
            ? "in das Gemeindeportal"
            : $"in die Gruppe <strong>{WebUtility.HtmlEncode(groupName)}</strong> im Gemeindeportal";

        var body = $"""
            <p>Guten Tag,</p>
            <p>{safeInviter} hat Sie {groupPart} eingeladen.</p>
            <p>Über den persönlichen Einladungslink können Sie Ihr Konto direkt anlegen und mitmachen:</p>
            <p><a href="{safeUrl}">Einladung annehmen</a></p>
            """;

        return SendEmailAsync(
            toEmail,
            string.IsNullOrWhiteSpace(groupName)
                ? "Einladung ins Gemeindeportal"
                : $"Einladung in die Gruppe „{groupName}“",
            body,
            inviteUrl,
            "Einladung annehmen",
            ct);
    }

    public async Task<IReadOnlyList<OutboxEmail>> GetRecentOutboxAsync(int take = 50, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.OutboxEmails
            .OrderByDescending(x => x.CreatedAt)
            .Take(take)
            .ToListAsync(ct);
    }
}
