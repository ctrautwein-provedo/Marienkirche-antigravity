using GemeindeApp.Core.Entities;
using GemeindeApp.Infrastructure.Services;
using Xunit;

namespace GemeindeApp.Tests;

public class CalendarQueryServiceTests
{
    [Fact]
    public async Task GetOccurrencesForUser_RespectsGroupMembership_PublicEvents_WorshipServices_AndDateRange()
    {
        using var factory = new TestDbFactory();
        var activeMember = await factory.CreateUserAsync("u-cal-active", "active@test.de", "Aktiv");
        var pendingMember = await factory.CreateUserAsync("u-cal-pending", "pending@test.de", "Wartend");
        var outsider = await factory.CreateUserAsync("u-cal-out", "out@test.de", "Extern");

        await using (var db = await factory.CreateDbContextAsync())
        {
            var choir = new ParishGroup { Name = "Posaunenchor", Description = "Bläser" };
            db.ParishGroups.Add(choir);
            await db.SaveChangesAsync();

            db.GroupMemberships.AddRange(
                new GroupMembership { GroupId = choir.Id, UserId = activeMember.Id, Status = MembershipStatus.Active },
                new GroupMembership { GroupId = choir.Id, UserId = pendingMember.Id, Status = MembershipStatus.Pending });

            // 1. Private group rehearsal inside range
            db.CalendarEvents.Add(new CalendarEvent
            {
                GroupId = choir.Id,
                Title = "Interne Probe",
                Location = "Gemeindesaal",
                StartLocal = new DateTime(2026, 6, 10, 19, 0, 0),
                EndLocal = new DateTime(2026, 6, 10, 20, 30, 0),
                IsPublicToParish = false
            });

            // 2. Public group concert inside range
            db.CalendarEvents.Add(new CalendarEvent
            {
                GroupId = choir.Id,
                Title = "Sommerkonzert",
                Location = "Kirche",
                StartLocal = new DateTime(2026, 6, 14, 17, 0, 0),
                EndLocal = new DateTime(2026, 6, 14, 18, 30, 0),
                IsPublicToParish = true
            });

            // 3. Parish-wide event outside range
            db.CalendarEvents.Add(new CalendarEvent
            {
                GroupId = null,
                Title = "Herbstfest",
                Location = "Kirchplatz",
                StartLocal = new DateTime(2026, 10, 1, 14, 0, 0),
                EndLocal = new DateTime(2026, 10, 1, 18, 0, 0),
                IsPublicToParish = true
            });

            // 4. Worship service inside range
            db.WorshipServices.Add(new WorshipService
            {
                Title = "Sonntagsgottesdienst",
                Location = "Marienkirche",
                StartLocal = new DateTime(2026, 6, 7, 10, 0, 0),
                EndLocal = new DateTime(2026, 6, 7, 11, 0, 0)
            });

            await db.SaveChangesAsync();
        }

        var svc = new CalendarQueryService(factory);
        var start = new DateOnly(2026, 6, 1);
        var end = new DateOnly(2026, 6, 30);

        // Active member sees worship + public concert + private rehearsal (3), NOT October event
        var activeOcc = await svc.GetOccurrencesForUserAsync(activeMember.Id, isAdmin: false, start, end);
        Assert.Equal(3, activeOcc.Count);
        Assert.Contains(activeOcc, o => o.Title == "Interne Probe");
        Assert.Contains(activeOcc, o => o.Title == "Sommerkonzert");
        Assert.Contains(activeOcc, o => o.Title == "Sonntagsgottesdienst");

        // Pending member & outsider do NOT see private rehearsal (only 2)
        var pendingOcc = await svc.GetOccurrencesForUserAsync(pendingMember.Id, isAdmin: false, start, end);
        Assert.Equal(2, pendingOcc.Count);
        Assert.DoesNotContain(pendingOcc, o => o.Title == "Interne Probe");

        var outsiderOcc = await svc.GetOccurrencesForUserAsync(outsider.Id, isAdmin: false, start, end);
        Assert.Equal(2, outsiderOcc.Count);

        // Admin sees everything in range (3)
        var adminOcc = await svc.GetOccurrencesForUserAsync(outsider.Id, isAdmin: true, start, end);
        Assert.Equal(3, adminOcc.Count);
    }
}
