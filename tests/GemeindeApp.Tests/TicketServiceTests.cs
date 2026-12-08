using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Realtime;
using GemeindeApp.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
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

    [Fact]
    public async Task MaintenanceAutoAssignsToDefaultHausmeister_SendsAssignmentEmail_AndRespectsCommentOptOut()
    {
        using var factory = new TestDbFactory();
        var admin = await factory.CreateUserAsync("u-t-admin", "tadmin@test.de", "Admin");
        var hausmeister = await factory.CreateUserAsync("u-t-hm", "hausmeister@test.de", "Herr Weber");
        var reporter = await factory.CreateUserAsync("u-t-rep", "reporter@test.de", "Clara");

        var config = new ConfigurationBuilder().Build();
        var emailSvc = new EmailNotificationService(factory, config, NullLogger<EmailNotificationService>.Instance);
        var svc = new TicketService(factory, new ParishLiveNotifier(), emailSvc);

        // Configure default Hausmeister
        await svc.SaveSettingsAsync(hausmeister.Id, null, isAdmin: true);

        // Reporter creates Maintenance ticket without selecting an assignee -> auto-assigned to Hausmeister + email sent
        var ticket = await svc.CreateTicketAsync(
            TicketType.Maintenance,
            "Lampe im Vorraum flackert",
            "Die Deckenlampe links am Eingang flackert stark.",
            "Vorraum",
            reporter.Id,
            dueDateUtc: DateTime.UtcNow.AddDays(-1));

        Assert.Equal(hausmeister.Id, ticket.AssignedToUserId);

        await using (var db = await factory.CreateDbContextAsync())
        {
            var outbox = await db.OutboxEmails.ToListAsync();
            Assert.Single(outbox);
            Assert.Equal("hausmeister@test.de", outbox[0].ToEmail);
            Assert.Contains($"#{ticket.Id}", outbox[0].Subject);
        }

        // Hausmeister disables comment/status emails -> comment from reporter should NOT email Hausmeister
        await using (var db = await factory.CreateDbContextAsync())
        {
            var hmEntity = await db.Users.FindAsync(hausmeister.Id);
            hmEntity!.ReceiveTicketCommentEmails = false;
            await db.SaveChangesAsync();
        }

        await svc.AddCommentAsync(ticket.Id, "Ist inzwischen ganz ausgefallen.", reporter.Id, isAdmin: false);

        await using (var db = await factory.CreateDbContextAsync())
        {
            var outbox = await db.OutboxEmails.ToListAsync();
            Assert.Single(outbox); // Still only the assignment email
        }

        // Hausmeister (assignee) can set status to InProgress and Closed, and reporter gets email (opt-in default)
        await svc.SetStatusAsync(ticket.Id, TicketStatus.InProgress, hausmeister.Id, isAdmin: false);
        await svc.SetStatusAsync(ticket.Id, TicketStatus.Closed, hausmeister.Id, isAdmin: false);

        await using (var db = await factory.CreateDbContextAsync())
        {
            var reporterEmails = await db.OutboxEmails.Where(e => e.ToEmail == "reporter@test.de").ToListAsync();
            Assert.Single(reporterEmails);
            Assert.Contains("Erledigt", reporterEmails[0].Subject);
        }
    }

    [Fact]
    public async Task PrivateTasks_Checklists_SelfClaim_AndDashboardStatsWorkCorrectly()
    {
        using var factory = new TestDbFactory();
        var creator = await factory.CreateUserAsync("u-p-creator", "creator@test.de", "Eva");
        var assignee = await factory.CreateUserAsync("u-p-assignee", "assignee@test.de", "Jonas");
        var outsider = await factory.CreateUserAsync("u-p-outsider", "outsider@test.de", "Paul");
        var svc = new TicketService(factory, new ParishLiveNotifier());

        // Create private task assigned to Jonas (overdue)
        var privateTask = await svc.CreateTicketAsync(
            TicketType.Task,
            "Spendenquittung prüfen",
            "Bitte vertraulich prüfen.",
            "Büro",
            creator.Id,
            priority: TicketPriority.High,
            assignedToUserId: assignee.Id,
            dueDateUtc: DateTime.UtcNow.AddDays(-2),
            isPrivate: true);

        // Create public unassigned task
        var publicTask = await svc.CreateTicketAsync(
            TicketType.Task,
            "Stühle im Gemeindesaal stellen",
            "Für Sonntag 40 Stühle stellen.",
            "Gemeindesaal",
            creator.Id);

        // Outsider sees only the public task, not the private task
        var outsiderTickets = await svc.GetTicketsAsync(viewerUserId: outsider.Id, viewerIsAdmin: false);
        Assert.Single(outsiderTickets);
        Assert.Equal(publicTask.Id, outsiderTickets[0].Id);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.GetTicketDetailsAsync(privateTask.Id, viewerUserId: outsider.Id, viewerIsAdmin: false));

        // Assignee sees private task in personal dashboard
        var myDash = await svc.GetMyDashboardTicketsAsync(assignee.Id, isAdmin: false);
        Assert.Single(myDash.AssignedToMe);
        Assert.Equal(privateTask.Id, myDash.AssignedToMe[0].Id);

        // Checklist CRUD
        var item = await svc.AddChecklistItemAsync(privateTask.Id, "Beleg kontrollieren", assignee.Id, isAdmin: false);
        await svc.ToggleChecklistItemAsync(item.Id, assignee.Id, isAdmin: false);
        var details = await svc.GetTicketDetailsAsync(privateTask.Id, assignee.Id, viewerIsAdmin: false);
        Assert.Single(details!.ChecklistItems);
        Assert.True(details.ChecklistItems.First().IsDone);

        // Dashboard stats for admin see 1 overdue & 1 unassigned
        var stats = await svc.GetDashboardStatsAsync(creator.Id, viewerIsAdmin: true);
        Assert.Equal(2, stats.TotalActive);
        Assert.Equal(1, stats.OverdueCount);
        Assert.Equal(1, stats.UnassignedActiveCount);

        // Outsider self-claims the public unassigned task -> moves to InProgress
        await svc.ClaimTicketAsync(publicTask.Id, outsider.Id, isAdmin: false);
        var claimed = await svc.GetTicketDetailsAsync(publicTask.Id, outsider.Id, viewerIsAdmin: false);
        Assert.Equal(outsider.Id, claimed!.AssignedToUserId);
        Assert.Equal(TicketStatus.InProgress, claimed.Status);
    }

    [Fact]
    public async Task GroupAssignment_NotifiesOnlyActiveMembers_GrantsGroupStatusAndPrivacyAccess_AndBlocksOutsiders()
    {
        using var factory = new TestDbFactory();
        var creator = await factory.CreateUserAsync("u-g-creator", "gcreator@test.de", "Ersteller");
        var activeMember = await factory.CreateUserAsync("u-g-active", "gactive@test.de", "Bau-Mitglied");
        var pendingMember = await factory.CreateUserAsync("u-g-pending", "gpending@test.de", "Wartend");
        var outsider = await factory.CreateUserAsync("u-g-out", "gout@test.de", "Fremd");

        int groupId;
        await using (var db = await factory.CreateDbContextAsync())
        {
            var group = new ParishGroup { Name = "Bauausschuss", Description = "Gebäude" };
            db.ParishGroups.Add(group);
            await db.SaveChangesAsync();
            groupId = group.Id;

            db.GroupMemberships.AddRange(
                new GroupMembership { GroupId = groupId, UserId = creator.Id, Status = MembershipStatus.Active },
                new GroupMembership { GroupId = groupId, UserId = activeMember.Id, Status = MembershipStatus.Active },
                new GroupMembership { GroupId = groupId, UserId = pendingMember.Id, Status = MembershipStatus.Pending });
            await db.SaveChangesAsync();
        }

        var emailSvc = new EmailNotificationService(factory, new ConfigurationBuilder().Build(), NullLogger<EmailNotificationService>.Instance);
        var svc = new TicketService(factory, new ParishLiveNotifier(), emailSvc);

        // Private ticket assigned to Bauausschuss -> only activeMember (not creator, not pendingMember) gets email
        var ticket = await svc.CreateTicketAsync(
            TicketType.Maintenance,
            "Dachrinne prüfen",
            "Nordseite kontrollieren.",
            "Kirchendach",
            creator.Id,
            assignedToGroupId: groupId,
            isPrivate: true);

        await using (var db = await factory.CreateDbContextAsync())
        {
            var recipients = await db.OutboxEmails.Select(e => e.ToEmail).ToListAsync();
            Assert.Single(recipients);
            Assert.Equal("gactive@test.de", recipients[0]);
        }

        // Active group member can view private ticket & move status to InProgress
        var details = await svc.GetTicketDetailsAsync(ticket.Id, activeMember.Id, viewerIsAdmin: false);
        Assert.NotNull(details);
        await svc.SetStatusAsync(ticket.Id, TicketStatus.InProgress, activeMember.Id, isAdmin: false);

        // Outsider cannot add checklist item or reassign
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.AddChecklistItemAsync(ticket.Id, "Unbefugt", outsider.Id, isAdmin: false));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.AssignTicketAsync(ticket.Id, outsider.Id, null, outsider.Id, isAdmin: false));
    }
}
