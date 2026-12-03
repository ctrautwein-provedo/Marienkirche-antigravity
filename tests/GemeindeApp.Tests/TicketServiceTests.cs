using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Realtime;
using GemeindeApp.Infrastructure.Services;
using Xunit;

namespace GemeindeApp.Tests;

public class TicketServiceTests
{
    [Fact]
    public async Task UsersCanViewAllTickets_FilterOwnTickets_AndOnlyEditOwnTickets()
    {
        using var factory = new TestDbFactory();
        var userA = await factory.CreateUserAsync("u-a", "a@test.de", "Anna");
        var userB = await factory.CreateUserAsync("u-b", "b@test.de", "Ben");
        var svc = new TicketService(factory, new ParishLiveNotifier());

        var tA = await svc.CreateTicketAsync(TicketType.Bug, "Kalender-Export fehlerhaft", "ICS-Link lädt nicht", "/kalender", userA.Id);
        var tB = await svc.CreateTicketAsync(TicketType.Idea, "Dunkelmodus", "Wäre abends angenehm", "Portal", userB.Id);

        // Both users see all tickets
        var all = await svc.GetTicketsAsync();
        Assert.Equal(2, all.Count);

        // Filter by own tickets
        var onlyA = await svc.GetTicketsAsync(onlyCreatedByUserId: userA.Id);
        Assert.Single(onlyA);
        Assert.Equal(tA.Id, onlyA[0].Id);

        // User A can edit own ticket
        await svc.UpdateTicketAsync(tA.Id, TicketType.Bug, "Kalender-Export korrigiert", "Neue Beschreibung", "/kalender", userA.Id, isAdmin: false);
        var updatedA = await svc.GetTicketDetailsAsync(tA.Id);
        Assert.Equal("Kalender-Export korrigiert", updatedA!.Title);

        // User A cannot edit User B's ticket
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.UpdateTicketAsync(tB.Id, TicketType.Idea, "Hack", "Text", null, userA.Id, isAdmin: false));
    }

    [Fact]
    public async Task AdminCanPrioritize_ChangeStatus_AddTextAndComments_AndGenerateAntigravityPrompt()
    {
        using var factory = new TestDbFactory();
        var admin = await factory.CreateUserAsync("u-admin", "admin@test.de", "Admin");
        var user = await factory.CreateUserAsync("u-user", "user@test.de", "Lukas");
        var svc = new TicketService(factory, new ParishLiveNotifier());

        var ticket = await svc.CreateTicketAsync(
            TicketType.Idea,
            "CSV-Export für Gruppenmitglieder",
            "Gruppenleiter sollten eine Mitgliederliste als CSV herunterladen können.",
            "/gruppen",
            user.Id);

        // Non-admin cannot prioritize, change status, add admin notes, or generate prompt
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SetPriorityAsync(ticket.Id, TicketPriority.High, isAdmin: false));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SetStatusAsync(ticket.Id, TicketStatus.Accepted, user.Id, isAdmin: false));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.UpdateAdminNotesAsync(ticket.Id, "Notiz", isAdmin: false));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GenerateAntigravityPromptAsync(ticket.Id, isAdmin: false));

        // Admin prioritizes, accepts, adds admin notes, comments, and user replies
        await svc.SetPriorityAsync(ticket.Id, TicketPriority.High, isAdmin: true);
        await svc.SetStatusAsync(ticket.Id, TicketStatus.Accepted, admin.Id, isAdmin: true);
        await svc.UpdateAdminNotesAsync(ticket.Id, "Bitte nur für Gruppenleitung und Admins sichtbar machen.", isAdmin: true);

        var adminComment = await svc.AddCommentAsync(ticket.Id, "Soll die Telefonnummer mit exportiert werden?", admin.Id, isAdmin: true);
        var userReply = await svc.AddCommentAsync(ticket.Id, "Ja, aber nur wenn Telefon sichtbar ist!", user.Id, isAdmin: false, parentCommentId: adminComment.Id);

        Assert.Equal(adminComment.Id, userReply.ParentCommentId);

        // Generate Antigravity prompt containing ALL information
        var prompt = await svc.GenerateAntigravityPromptAsync(ticket.Id, isAdmin: true);
        Assert.Contains($"#{ticket.Id}", prompt);
        Assert.Contains("Idee zur Verbesserung", prompt);
        Assert.Contains("Hoch", prompt);
        Assert.Contains("Angenommen", prompt);
        Assert.Contains("CSV-Export für Gruppenmitglieder", prompt);
        Assert.Contains("Bitte nur für Gruppenleitung und Admins sichtbar machen.", prompt);
        Assert.Contains("Soll die Telefonnummer mit exportiert werden?", prompt);
        Assert.Contains("Ja, aber nur wenn Telefon sichtbar ist!", prompt);
        Assert.Contains("Antwort auf Admin", prompt);

        // Admin rejects and closes ticket
        await svc.SetStatusAsync(ticket.Id, TicketStatus.Rejected, admin.Id, isAdmin: true);
        var rejected = await svc.GetTicketDetailsAsync(ticket.Id);
        Assert.Equal(TicketStatus.Rejected, rejected!.Status);

        await svc.SetStatusAsync(ticket.Id, TicketStatus.Closed, admin.Id, isAdmin: true);
        var closed = await svc.GetTicketDetailsAsync(ticket.Id);
        Assert.Equal(TicketStatus.Closed, closed!.Status);
        Assert.NotNull(closed.ClosedAtUtc);
    }
}
