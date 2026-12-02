using GemeindeApp.Core.Authorization;
using GemeindeApp.Core.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Data;

public static class KirchenvorstandSeeder
{
    public static async Task SeedAsync(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager)
    {
        var hasMeetings = await db.CouncilMeetings.AnyAsync();
        if (!hasMeetings)
        {
            var kvUser = await EnsureKvSeedUserAsync(userManager);

            foreach (var email in new[] { "admin@kirchgemeinde.local", "pfarramt@kirchgemeinde.local", "glueer@kirchgemeinde.local" })
            {
                var staff = await userManager.FindByEmailAsync(email);
                if (staff is not null && !await userManager.IsInRoleAsync(staff, AppRoles.Kirchenvorstand))
                {
                    await userManager.AddToRoleAsync(staff, AppRoles.Kirchenvorstand);
                }
            }

            var admin = await userManager.FindByEmailAsync("admin@kirchgemeinde.local");
            var kaltofen = await userManager.FindByEmailAsync("pfarramt@kirchgemeinde.local");
            var glueer = await userManager.FindByEmailAsync("glueer@kirchgemeinde.local");

            const string novProtocolMarkdown = """
                ## Protokoll der ordentlichen Kirchenvorstandssitzung vom 12.11.2026

                **Ort:** Pfarrhaus, Dorstigstraße 5  
                **Zeit:** 19:00 – 21:00 Uhr  
                **Andacht:** Pfarrerin Friederike Kaltofen (Psalm 121)  
                **Protokollführung:** Sabine Hoffmann  

                ### TOP 1: Begrüßung & Feststellung der Beschlussfähigkeit
                Der Kirchenvorstand ist mit 8 von 9 Mitgliedern beschlussfähig. Die Tagesordnung wird einstimmig angenommen.

                ### TOP 2: Haushaltsentwurf 2027 & Rücklagenplanung
                - Der Zwischenstand zum Haushalt 2026 liegt im Plan; geringere Heizkosten im Frühjahr entlasten die Bauunterhaltung.
                - **Beschluss:** Der Entwurf des Haushaltsplans 2027 wird mit den besprochenen Positionen für Jugendarbeit und Kirchenmusik freigegeben *(8 Ja, 0 Nein, 0 Enthaltungen)*.

                ### TOP 3: Advent & Weihnachtszeit 2026
                - Kirchweihgottesdienst am 13.12.2026 mit anschließendem Kirchenkaffee im Pfarrhaus.
                - Vorbereitung des Lebendigen Adventskalenders („Nine Lessons and Carols“ am 19.12.2026).

                ### TOP 4: Verschiedenes & nächster Termin
                Nächste ordentliche Sitzung am 03.12.2026 um 19:00 Uhr.
                """;

            const string decDraftMarkdown = """
                ## Vorläufiges Protokoll: Ordentliche KV-Sitzung vom 03.12.2026

                **Ort:** Pfarrhaus, Dorstigstraße 5  
                **Beginn:** 19:00 Uhr  
                **Andacht:** Pfarrer Paul Glüer (Jesaja 40,1–5 – „Tröstet mein Volk“)  
                **Protokollführung:** Sabine Hoffmann  

                ### TOP 1: Genehmigung des Protokolls vom 12.11.2026
                Das Protokoll der Sitzung vom 12.11.2026 (KV-2026-10) wird **einstimmig (8 Ja, 0 Nein, 0 Enthaltungen)** abgenommen.

                ### TOP 2: Kirchweihfest & Adventskonzerte
                - Rückblick auf die Vorbereitungen für das Adventskonzert (05.12.) und den Kirchweihsonntag (13.12.).
                - Dank an den Kantoreichor, den Posaunenchor und alle ehrenamtlichen Helferinnen.

                ### TOP 3: Bauausschuss – Orgelwartung & Beleuchtung
                - Angebot zur Wartung der Kirchenbeleuchtung im Altarraum liegt vor. *(Prüfung durch Bauausschuss bis Januar-Sitzung; Endfassung noch mit Kostenstelle ergänzen)*

                ### TOP 4: Offene Punkte (noch zu ergänzen)
                - Terminabgleich Neujahrsempfang mit dem Gemeindebeirat.
                """;

            const string janAgendaMarkdown = """
                ## Tagesordnung: KV-Sitzung Januar 2027 – Jahresplanung

                1. **Andacht & Ankommen** *(Dienst noch offen – gerne übernehmen)*
                2. **Abnahme des vorläufigen Protokolls vom 03.12.2026**
                3. **Jahresplanung 2027:** Konzerte, Gemeindeausflug, Konfirmation, Sommerkirche
                4. **Haushalt & Bau:** Aktuelle Angebote aus dem Bauausschuss
                5. **Gemeindeleben & Digitales:** Erfahrungen mit dem Gemeindeportal & CMS
                6. **Sonstiges & nächste Termine**
                """;

            var m1 = new CouncilMeeting
            {
                Title = "Ordentliche KV-Sitzung November 2026",
                StartLocal = new DateTime(2026, 11, 12, 19, 0, 0),
                EndLocal = new DateTime(2026, 11, 12, 21, 0, 0),
                Location = "Pfarrhaus, Dorstigstraße 5",
                AgendaMarkdown = "TOP 1 Begrüßung · TOP 2 Haushaltsentwurf 2027 · TOP 3 Advent & Weihnachten · TOP 4 Verschiedenes",
                Notes = "Protokoll in der Dezember-Sitzung abgenommen.",
                MinuteTakerUserId = kvUser.Id,
                DevotionUserId = kaltofen?.Id,
                DevotionTopic = "Psalm 121",
                ProtocolStatus = CouncilProtocolStatus.Approved,
                DraftProtocolMarkdown = novProtocolMarkdown,
                DraftUpdatedAtUtc = new DateTime(2026, 11, 14, 10, 0, 0, DateTimeKind.Utc),
                DraftUpdatedByUserId = kvUser.Id,
                ApprovedProtocolMarkdown = novProtocolMarkdown,
                ProtocolApprovedOn = new DateOnly(2026, 12, 3),
                ApprovalNumber = "KV-2026-10",
                ApprovedInMeetingNote = "Einstimmig abgenommen (8 Ja, 0 Nein, 0 Enthaltungen)",
                ProtocolApprovedByUserId = kaltofen?.Id ?? admin?.Id,
                ProtocolApprovedAtUtc = new DateTime(2026, 12, 3, 19, 20, 0, DateTimeKind.Utc),
                CreatedAtUtc = new DateTime(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc),
                CreatedByUserId = admin?.Id,
                ProtocolRevisions =
                [
                    new CouncilProtocolRevision
                    {
                        MarkdownContent = novProtocolMarkdown,
                        Summary = "Protokoll abgenommen (KV-2026-10)",
                        IsApprovalSnapshot = true,
                        EditedAtUtc = new DateTime(2026, 12, 3, 19, 20, 0, DateTimeKind.Utc),
                        EditedByUserId = kaltofen?.Id ?? kvUser.Id
                    }
                ]
            };

            var m2 = new CouncilMeeting
            {
                Title = "Ordentliche KV-Sitzung Dezember 2026",
                StartLocal = new DateTime(2026, 12, 3, 19, 0, 0),
                EndLocal = new DateTime(2026, 12, 3, 21, 0, 0),
                Location = "Pfarrhaus, Dorstigstraße 5",
                AgendaMarkdown = "TOP 1 Protokoll 12.11. · TOP 2 Kirchweihfest & Advent · TOP 3 Bauausschuss · TOP 4 Neujahrsempfang",
                Notes = "Vorläufiges Protokoll liegt zur Durchsicht und Abnahme in der Januar-Sitzung bereit.",
                MinuteTakerUserId = kvUser.Id,
                DevotionUserId = glueer?.Id,
                DevotionTopic = "Jesaja 40,1–5",
                ProtocolStatus = CouncilProtocolStatus.Draft,
                DraftProtocolMarkdown = decDraftMarkdown,
                DraftUpdatedAtUtc = new DateTime(2026, 12, 4, 9, 30, 0, DateTimeKind.Utc),
                DraftUpdatedByUserId = kvUser.Id,
                CreatedAtUtc = new DateTime(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc),
                CreatedByUserId = admin?.Id,
                ProtocolRevisions =
                [
                    new CouncilProtocolRevision
                    {
                        MarkdownContent = decDraftMarkdown,
                        Summary = "Vorläufiges Protokoll eingestellt",
                        IsApprovalSnapshot = false,
                        EditedAtUtc = new DateTime(2026, 12, 4, 9, 30, 0, DateTimeKind.Utc),
                        EditedByUserId = kvUser.Id
                    }
                ]
            };

            var m3 = new CouncilMeeting
            {
                Title = "KV-Sitzung Januar 2027 – Jahresplanung",
                StartLocal = new DateTime(2027, 1, 14, 19, 0, 0),
                EndLocal = new DateTime(2027, 1, 14, 21, 0, 0),
                Location = "Pfarrhaus, Dorstigstraße 5",
                AgendaMarkdown = janAgendaMarkdown,
                Notes = "Bitte Aufgaben für Protokoll und Andacht frühzeitig übernehmen.",
                ProtocolStatus = CouncilProtocolStatus.None,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = admin?.Id
            };

            db.CouncilMeetings.AddRange(m1, m2, m3);
            await db.SaveChangesAsync();
        }

        if (!await db.WikiPages.AnyAsync(p => p.IsKirchenvorstandOnly))
        {
            var creator = await userManager.FindByEmailAsync("pfarramt@kirchgemeinde.local")
                          ?? await userManager.FindByEmailAsync("admin@kirchgemeinde.local");

            const string rulesMarkdown = """
                ## Geschäftsordnung & Ausschüsse des Kirchenvorstands

                Dieser Wiki-Bereich ist **ausschließlich für Mitglieder des Kirchenvorstands** sowie Admin-Konten sichtbar.

                ### Ausschüsse & Zuständigkeiten
                - **Bau- & Grundstücksausschuss:** Laufende Bauunterhaltung von Marienkirche und Pfarrhaus (Dorstigstraße 5)
                - **Finanzausschuss:** Haushaltsüberwachung, Kollektenplan, Rücklagen und Spendenabrechnung
                - **Gemeindebrief & Kommunikation:** Abstimmung der Schwerpunktthemen und offiziellen Stellungnahmen

                ### Protokollablauf
                1. Zu Beginn bzw. im Vorfeld jeder Sitzung werden **Protokollant** und **Andacht** festgelegt.
                2. Nach der Sitzung stellt der Protokollant das **vorläufige Protokoll** unter *KV-Sitzungen* ein.
                3. Nach Beschluss in der Folgesitzung wird das Protokoll **abgenommen** und in das Protokollarchiv übernommen.
                """;

            const string financeMarkdown = """
                ## Bau- & Haushaltsplanung 2027 (Vertrauliche KV-Arbeitsseite)

                Hier sammeln wir Kostenvoranschläge, Prüfaufträge und Beschlussvorlagen für die Haushaltsberatung 2027.

                ### Schwerpunkte 2027
                - Überprüfung der Kirchenbeleuchtung (LED-Umrüstung im Kirchenschiff)
                - Turnusmäßige Orgelwartung im Frühjahr 2027
                - Energie- und Heizkostenvergleich Pfarrhaus / Kirche
                """;

            var kvRulesWiki = new WikiPage
            {
                Slug = "kv-geschaeftsordnung-und-ausschuesse",
                Title = "Geschäftsordnung, Ausschüsse & Zuständigkeiten im KV",
                Category = "Kirchenvorstand",
                IsKirchenvorstandOnly = true,
                EnableBuffetList = false,
                MarkdownContent = rulesMarkdown,
                UpdatedAt = DateTime.UtcNow,
                UpdatedByUserId = creator?.Id
            };

            var kvFinanceWiki = new WikiPage
            {
                Slug = "kv-bau-und-finanzplanung-2027",
                Title = "Bau- & Haushaltsplanung 2027 (Vertraulich)",
                Category = "Finanzen & Bau",
                IsKirchenvorstandOnly = true,
                EnableBuffetList = true,
                BuffetTitle = "Offene Prüfpunkte vor der Sitzung",
                MarkdownContent = financeMarkdown,
                UpdatedAt = DateTime.UtcNow,
                UpdatedByUserId = creator?.Id
            };

            db.WikiPages.AddRange(kvRulesWiki, kvFinanceWiki);
            await db.SaveChangesAsync();

            db.WikiRevisions.AddRange(
                new WikiRevision
                {
                    WikiPageId = kvRulesWiki.Id,
                    MarkdownContent = rulesMarkdown,
                    Summary = "Kirchenvorstands-Wiki eingerichtet",
                    EditedAt = DateTime.UtcNow,
                    EditedByUserId = creator?.Id
                },
                new WikiRevision
                {
                    WikiPageId = kvFinanceWiki.Id,
                    MarkdownContent = financeMarkdown,
                    Summary = "Arbeitsseite für Haushaltsberatung 2027 angelegt",
                    EditedAt = DateTime.UtcNow,
                    EditedByUserId = creator?.Id
                }
            );

            db.WikiBuffetItems.AddRange(
                new WikiBuffetItem
                {
                    WikiPageId = kvFinanceWiki.Id,
                    ItemName = "Zweites Vergleichsangebot für Beleuchtung im Altarraum einholen",
                    DietaryOrHelperNote = "Bauausschuss",
                    SortOrder = 1
                },
                new WikiBuffetItem
                {
                    WikiPageId = kvFinanceWiki.Id,
                    ItemName = "Kirchensteuerzuweisung & Spendenstand Q4 zusammenstellen",
                    DietaryOrHelperNote = "Finanzausschuss",
                    SortOrder = 2
                }
            );

            await db.SaveChangesAsync();
        }
    }

    private static async Task<ApplicationUser> EnsureKvSeedUserAsync(UserManager<ApplicationUser> userManager)
    {
        const string email = "kv@kirchgemeinde.local";
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                DisplayName = "Sabine Hoffmann",
                PhoneNumber = "0341 8612310",
                PhoneVisibleToMembers = true,
                Bio = "Mitglied des Kirchenvorstands der Marienkirchgemeinde Leipzig-Stötteritz.",
                EmailConfirmed = true,
                IsActive = true
            };
            var res = await userManager.CreateAsync(user, "Gemeinde2026!");
            if (!res.Succeeded)
            {
                throw new InvalidOperationException($"KV-Seed-User konnte nicht erstellt werden: {string.Join(", ", res.Errors.Select(e => e.Description))}");
            }
        }

        foreach (var role in new[] { AppRoles.Benutzer, AppRoles.Kirchenvorstand })
        {
            if (!await userManager.IsInRoleAsync(user, role))
            {
                await userManager.AddToRoleAsync(user, role);
            }
        }

        return user;
    }
}
