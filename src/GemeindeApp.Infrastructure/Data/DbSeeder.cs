using GemeindeApp.Core.Authorization;
using GemeindeApp.Core.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GemeindeApp.Infrastructure.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(
        IServiceProvider services,
        string? contentRootPath = null,
        bool allowDemoAccounts = false)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        await db.Database.EnsureCreatedAsync();
        await CmsSchemaUpgrader.EnsureCmsTablesAsync(db);
        await KirchenvorstandSchemaUpgrader.EnsureSchemaAsync(db);
        await GroupSchemaUpgrader.EnsureSchemaAsync(db);
        await TicketSchemaUpgrader.EnsureSchemaAsync(db);

        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        await ActivateDemoUsersAsync(db, allowDemoAccounts);
        

        if (await db.ParishGroups.AnyAsync())
        {
            await CmsSeeder.SeedAsync(db, userManager, contentRootPath);
            await KirchenvorstandSeeder.SeedAsync(db, userManager);
            return;
        }

        var admin = await EnsureUserAsync(
            userManager,
            "admin@kirchgemeinde.local",
            "Pfarramt Stötteritz (Dorstigstr. 5)",
            "0341 8612300",
            phoneVisible: true,
            "Gemeindebüro der Ev.-Luth. Marienkirchgemeinde Leipzig-Stötteritz (kg.leipzig_stoetteritz@evlks.de).",
            [AppRoles.Admin, AppRoles.GottesdienstPlaner, AppRoles.Benutzer]);

        var kaltofen = await EnsureUserAsync(
            userManager,
            "pfarramt@kirchgemeinde.local",
            "Pfarrerin Friederike Kaltofen",
            "0341 8612301",
            phoneVisible: true,
            "Pfarrerin an der Marienkirche Leipzig-Stötteritz. Zuständig für Gottesdienste, Seelsorge und Kindergruppen.",
            [AppRoles.GottesdienstPlaner, AppRoles.Benutzer]);

        var glueer = await EnsureUserAsync(
            userManager,
            "glueer@kirchgemeinde.local",
            "Pfarrer Paul Glüer",
            "0341 8612302",
            phoneVisible: true,
            "Pfarrer an der Marienkirche Leipzig-Stötteritz. Zuständig für Gottesdienste, Junge Gemeinde und Gesprächskreise.",
            [AppRoles.GottesdienstPlaner, AppRoles.Benutzer]);

        var apel = await EnsureUserAsync(
            userManager,
            "musik@kirchgemeinde.local",
            "Kantor Reimar Apel",
            "0341 8612303",
            phoneVisible: true,
            "Kantor der Marienkirchgemeinde – Leitung von Kantoreichor, Kurrende sowie Organisation der Stötteritzer Sommerkonzerte.",
            [AppRoles.Benutzer]);

        var flesch = await EnsureUserAsync(
            userManager,
            "posaunen@kirchgemeinde.local",
            "Frieder Flesch",
            "0341 8612304",
            phoneVisible: true,
            "Leitung des Posaunenchors Stötteritz.",
            [AppRoles.Benutzer]);

        var oertel = await EnsureUserAsync(
            userManager,
            "floeten@kirchgemeinde.local",
            "Christiane Oertel",
            "0341 8612305",
            phoneVisible: false,
            "Leitung des Blockflötenquartetts in der Marienkirche.",
            [AppRoles.Benutzer]);

        var member = await EnsureUserAsync(
            userManager,
            "mitglied@kirchgemeinde.local",
            "Lukas Becker",
            "0151 23456783",
            phoneVisible: false,
            "Ehrenamtlicher in der Gemeindeband „#Hashtag“, im Nachhaltigkeitsausschuss und Lektor.",
            [AppRoles.Benutzer]);

            await ActivateDemoUsersAsync(db, allowDemoAccounts);
        

        // Musikensembles & Gruppen der Ev.-Luth. Marienkirchgemeinde Leipzig-Stötteritz
        var kantoreichor = new ParishGroup
        {
            Name = "Kantoreichor der Marienkirche",
            Description = "Etwa 25 Sängerinnen und Sänger gestalten Liedsätze, Choräle, Motetten, Kanons sowie kleinere Kantaten, Messen und das traditionelle Adventskonzert.",
            Category = GroupCategory.Musik,
            IsOpen = false,
            JoinMode = GroupJoinMode.RequestToJoin,
            RegularScheduleText = "Mittwochs, 19:30 – 21:00 Uhr (außer Sommerferien)",
            MeetingPlace = "Pfarrhaus, Dorstigstraße 5"
        };

        var posaunenchor = new ParishGroup
        {
            Name = "Posaunenchor Stötteritz",
            Description = "Bläserinnen und Bläser jeden Alters aus Stötteritz, Thonberg und weiteren Leipziger Gemeinden. Repertoire: Choräle, Intraden, Gospel, Swing und Volkslieder; ca. 15 Gottesdienste im Jahr.",
            Category = GroupCategory.Musik,
            IsOpen = false,
            JoinMode = GroupJoinMode.RequestToJoin,
            RegularScheduleText = "Montags, 18:00 – 19:30 Uhr (außer Sommerferien)",
            MeetingPlace = "Pfarrhaus, Dorstigstraße 5"
        };

        var kurrende = new ParishGroup
        {
            Name = "Kurrende (Kinderchor)",
            Description = "Kinderchor für Vorschulkinder sowie Kinder der 1. bis 6. Klasse. Stimmbildung, Kinderlieder, Gottesdienstauftritte und ein jährliches Sommer-Musical.",
            Category = GroupCategory.Musik,
            IsOpen = true,
            JoinMode = GroupJoinMode.Open,
            RegularScheduleText = "Montags, 16:00 – 16:30 Uhr (außer in den Ferien)",
            MeetingPlace = "Pfarrhaus, Dorstigstraße 5"
        };

        var hashtagBand = new ParishGroup
        {
            Name = "Gemeindeband „#Hashtag“",
            Description = "Die junge Band der Marienkirchgemeinde (seit 2019) für moderne Pop- und Rockmusik in Gottesdiensten, bei Gemeindefesten und Konzerten.",
            Category = GroupCategory.Musik,
            IsOpen = false,
            JoinMode = GroupJoinMode.RequestToJoin,
            RegularScheduleText = "Donnerstags, 19:30 – 21:00 Uhr",
            MeetingPlace = "Gemeindehaus, Dorstigstraße 5"
        };

        var floetenquartett = new ParishGroup
        {
            Name = "Blockflötenquartett",
            Description = "Kammermusikalisches Ensemble unter Leitung von Christiane Oertel zur Mitgestaltung von Gottesdiensten und Konzerten.",
            Category = GroupCategory.Musik,
            IsOpen = false,
            JoinMode = GroupJoinMode.InviteOnly,
            RegularScheduleText = "Nach Vereinbarung",
            MeetingPlace = "Pfarrhaus, Dorstigstraße 5"
        };

        var nachhaltigkeit = new ParishGroup
        {
            Name = "Nachhaltigkeitsausschuss",
            Description = "Kreis Engagierter für Bewahrung der Schöpfung, ökofaire Beschaffung (u. a. Fairtrade-Kirchenkaffee) und ressourcenschonende Projekte in der Gemeinde.",
            Category = GroupCategory.Ausschuss,
            IsOpen = true,
            RegularScheduleText = "Monatlich nach Absprache",
            MeetingPlace = "Pfarrhaus, Dorstigstraße 5"
        };

        var jungeGemeinde = new ParishGroup
        {
            Name = "Junge Gemeinde (JG)",
            Description = "Offener Treffpunkt für Jugendliche und junge Erwachsene – Austausch über Glauben, Alltag, gemeinsame Abende und Aktionen.",
            Category = GroupCategory.Jugend,
            IsOpen = true,
            RegularScheduleText = "Wöchentlich am Abend",
            MeetingPlace = "JG-Räume, Dorstigstraße 5"
        };

        var kallesFreunde = new ParishGroup
        {
            Name = "Kalles Freunde (Kindertreff)",
            Description = "Monatlicher Kindervormittag mit der Handpuppe „Kalle“ – mit biblischen Geschichten, Basteln, Singen und Entdeckungen.",
            Category = GroupCategory.Jugend,
            IsOpen = true,
            RegularScheduleText = "Monatlich samstags, 09:30 – 12:00 Uhr",
            MeetingPlace = "Pfarrhaus, Dorstigstraße 5"
        };

        var einfallspinsel = new ParishGroup
        {
            Name = "Malgruppe „Einfallspinsel“",
            Description = "Bunt gemischte Mal- und Kreativgruppe aus JG-lies, Freunden und Interessierten zum gemeinsamen Malen, Werken, Nähen und Austauschen.",
            Category = GroupCategory.Gemeindeleben,
            IsOpen = true,
            RegularScheduleText = "Freitagabends ab 19:30 Uhr",
            MeetingPlace = "Pfarrhaus, Dorstigstraße 5"
        };

        var vergissMeinNicht = new ParishGroup
        {
            Name = "Frauenkreis „Vergiss mein nicht“",
            Description = "Monatlicher Kreis (Frühstück oder kreativer Abend) als fröhlicher Farbtupfer im Alltag für Frauen verschiedenen Alters.",
            Category = GroupCategory.Gemeindeleben,
            IsOpen = true,
            RegularScheduleText = "Monatlich nach Ankündigung",
            MeetingPlace = "Pfarrhaus, Dorstigstraße 5"
        };

        var gebetskreis = new ParishGroup
        {
            Name = "Gebetskreis & Morgenlob",
            Description = "Gemeinsames Beten und Innehalten: Morgenlob am Freitagmorgen in der Marienkirche sowie 14-täglicher Gebetskreis am Abend.",
            Category = GroupCategory.Seelsorge,
            IsOpen = true,
            RegularScheduleText = "Gebetskreis 14-täglich Mi 18:30 Uhr · Morgenlob Fr 08:30 Uhr",
            MeetingPlace = "Marienkirche / Pfarrhaus"
        };

        var seniorenBibel = new ParishGroup
        {
            Name = "Seniorentreff & Bibelabend",
            Description = "14-täglicher Seniorentreff vormittags mit Vortrag, Gespräch, Kaffee & Kuchen (Fahrdienst auf Wunsch bestellbar) sowie monatlicher Bibelabend.",
            Category = GroupCategory.Seelsorge,
            IsOpen = true,
            RegularScheduleText = "Seniorentreff 14-täglich vormittags · Bibelabend monatlich 19:00 Uhr",
            MeetingPlace = "Pfarrhaus, Dorstigstraße 5"
        };

        var kochSpiele = new ParishGroup
        {
            Name = "Kochgruppe & Spieleabend",
            Description = "Gemeinsames Kochen für Jung und Alt (14 bis 80 Jahre) in der Gemeindeküche sowie offene Spieleabende in geselliger Runde.",
            Category = GroupCategory.Gemeindeleben,
            IsOpen = true,
            RegularScheduleText = "Einzeltermine abends, 18:00 – 20:30 Uhr",
            MeetingPlace = "Gemeindeküche / Pfarrhaus, Dorstigstraße 5"
        };

        ParishGroup[] allGroups =
        [
            kantoreichor, posaunenchor, kurrende, hashtagBand, floetenquartett,
            nachhaltigkeit, jungeGemeinde, kallesFreunde, einfallspinsel,
            vergissMeinNicht, gebetskreis, seniorenBibel, kochSpiele
        ];

        db.ParishGroups.AddRange(allGroups);
        await db.SaveChangesAsync();

        db.GroupMemberships.AddRange(
            new GroupMembership { GroupId = kantoreichor.Id, UserId = apel.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = kantoreichor.Id, UserId = admin.Id, Role = GroupMemberRole.Member, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = posaunenchor.Id, UserId = flesch.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = posaunenchor.Id, UserId = admin.Id, Role = GroupMemberRole.Member, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = kurrende.Id, UserId = apel.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = kurrende.Id, UserId = kaltofen.Id, Role = GroupMemberRole.Member, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = hashtagBand.Id, UserId = apel.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = hashtagBand.Id, UserId = member.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = floetenquartett.Id, UserId = oertel.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = nachhaltigkeit.Id, UserId = member.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = nachhaltigkeit.Id, UserId = kaltofen.Id, Role = GroupMemberRole.Member, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = jungeGemeinde.Id, UserId = glueer.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = jungeGemeinde.Id, UserId = member.Id, Role = GroupMemberRole.Member, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = kallesFreunde.Id, UserId = kaltofen.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = einfallspinsel.Id, UserId = member.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = vergissMeinNicht.Id, UserId = kaltofen.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = gebetskreis.Id, UserId = glueer.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = gebetskreis.Id, UserId = admin.Id, Role = GroupMemberRole.Member, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = seniorenBibel.Id, UserId = glueer.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = seniorenBibel.Id, UserId = kaltofen.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = kochSpiele.Id, UserId = admin.Id, Role = GroupMemberRole.Leader, Status = MembershipStatus.Active },
            new GroupMembership { GroupId = kochSpiele.Id, UserId = member.Id, Role = GroupMemberRole.Member, Status = MembershipStatus.Active }
        );

        // Termine & Konzerte der Marienkirchgemeinde (Dezember 2026 – Mai 2027)
        var seriesEnd = new DateOnly(2027, 6, 30);

        db.CalendarEvents.AddRange(
            new CalendarEvent
            {
                GroupId = kantoreichor.Id,
                Title = "Chorprobe Kantoreichor",
                Description = "Proben für Kantaten, Motetten und Adventsmusik (außer Sommerferien).",
                Location = "Pfarrhaus, Dorstigstraße 5",
                StartLocal = new DateTime(2026, 12, 2, 19, 30, 0),
                EndLocal = new DateTime(2026, 12, 2, 21, 0, 0),
                Category = EventCategory.Gruppe,
                IsPublicToParish = false,
                RecurrencePattern = RecurrencePattern.Weekly,
                RecurrenceUntil = seriesEnd,
                CancelledDatesCsv = "2026-12-30",
                CreatedByUserId = apel.Id
            },
            new CalendarEvent
            {
                GroupId = gebetskreis.Id,
                Title = "Gebetskreis",
                Description = "14-täglicher Gebetskreis der Marienkirchgemeinde (u. a. 03.12. & 17.12.2026).",
                Location = "Pfarrhaus, Dorstigstraße 5",
                StartLocal = new DateTime(2026, 12, 3, 18, 30, 0),
                EndLocal = new DateTime(2026, 12, 3, 19, 30, 0),
                Category = EventCategory.Gruppe,
                IsPublicToParish = true,
                RecurrencePattern = RecurrencePattern.BiWeekly,
                RecurrenceUntil = seriesEnd,
                CreatedByUserId = glueer.Id
            },
            new CalendarEvent
            {
                GroupId = gebetskreis.Id,
                Title = "Morgenlob",
                Description = "Gemeinsamer Start in den Tag mit Gebet, Psalm und Lied (04.12., 11.12. usw.).",
                Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
                StartLocal = new DateTime(2026, 12, 4, 8, 30, 0),
                EndLocal = new DateTime(2026, 12, 4, 9, 0, 0),
                Category = EventCategory.Gemeinde,
                IsPublicToParish = true,
                RecurrencePattern = RecurrencePattern.Weekly,
                RecurrenceUntil = seriesEnd,
                CancelledDatesCsv = "2026-12-25,2027-01-01",
                CreatedByUserId = glueer.Id
            },
            new CalendarEvent
            {
                GroupId = einfallspinsel.Id,
                Title = "Malgruppe „Einfallspinsel“",
                Description = "Gemeinsames Malen, Werken, Nähen und Austauschen.",
                Location = "Pfarrhaus, Dorstigstraße 5",
                StartLocal = new DateTime(2026, 12, 4, 19, 30, 0),
                EndLocal = new DateTime(2026, 12, 4, 21, 30, 0),
                Category = EventCategory.Gruppe,
                IsPublicToParish = true,
                RecurrencePattern = RecurrencePattern.Weekly,
                RecurrenceUntil = seriesEnd,
                CancelledDatesCsv = "2026-12-25",
                CreatedByUserId = member.Id
            },
            new CalendarEvent
            {
                GroupId = kantoreichor.Id,
                Title = "Adventskonzert der Kirchgemeinde",
                Description = "Chöre und Ensembles der Gemeinde gestalten einen festlichen Nachmittag (u. a. J. S. Bach BWV 62 „Nun komm, der Heiden Heiland“, Vivaldi „Gloria“ & Adventslieder zum Mitsingen). Eintritt frei, um Spende wird gebeten.",
                Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
                StartLocal = new DateTime(2026, 12, 5, 16, 0, 0),
                EndLocal = new DateTime(2026, 12, 5, 17, 30, 0),
                Category = EventCategory.Konzert,
                IsPublicToParish = true,
                RecurrencePattern = RecurrencePattern.None,
                CreatedByUserId = apel.Id
            },
            new CalendarEvent
            {
                GroupId = kurrende.Id,
                Title = "Probe der Kurrende (Kinderchor)",
                Description = "Vorschulkinder und Klassen 1–6 (außer in den Schulferien).",
                Location = "Pfarrhaus, Dorstigstraße 5",
                StartLocal = new DateTime(2026, 12, 7, 16, 0, 0),
                EndLocal = new DateTime(2026, 12, 7, 16, 30, 0),
                Category = EventCategory.Gruppe,
                IsPublicToParish = false,
                RecurrencePattern = RecurrencePattern.Weekly,
                RecurrenceUntil = seriesEnd,
                CancelledDatesCsv = "2026-12-28",
                CreatedByUserId = apel.Id
            },
            new CalendarEvent
            {
                GroupId = posaunenchor.Id,
                Title = "Probe Posaunenchor Stötteritz",
                Description = "Bläserprobe unter Leitung von Frieder Flesch (außer Sommerferien).",
                Location = "Pfarrhaus, Dorstigstraße 5",
                StartLocal = new DateTime(2026, 12, 7, 18, 0, 0),
                EndLocal = new DateTime(2026, 12, 7, 19, 30, 0),
                Category = EventCategory.Gruppe,
                IsPublicToParish = false,
                RecurrencePattern = RecurrencePattern.Weekly,
                RecurrenceUntil = seriesEnd,
                CancelledDatesCsv = "2026-12-28",
                CreatedByUserId = flesch.Id
            },
            new CalendarEvent
            {
                GroupId = hashtagBand.Id,
                Title = "Bandprobe „#Hashtag“",
                Description = "Vorbereitung auf Familiengottesdienste und Gemeindefeste.",
                Location = "Gemeindehaus, Dorstigstraße 5",
                StartLocal = new DateTime(2026, 12, 10, 19, 30, 0),
                EndLocal = new DateTime(2026, 12, 10, 21, 0, 0),
                Category = EventCategory.Gruppe,
                IsPublicToParish = false,
                RecurrencePattern = RecurrencePattern.Weekly,
                RecurrenceUntil = seriesEnd,
                CancelledDatesCsv = "2026-12-24,2026-12-31",
                CreatedByUserId = apel.Id
            },
            new CalendarEvent
            {
                GroupId = kallesFreunde.Id,
                Title = "Kindervormittag „Kalles Freunde“",
                Description = "Geschichten, Basteln, Singen & Entdecken mit Handpuppe Kalle.",
                Location = "Pfarrhaus, Dorstigstraße 5",
                StartLocal = new DateTime(2026, 12, 12, 9, 30, 0),
                EndLocal = new DateTime(2026, 12, 12, 12, 0, 0),
                Category = EventCategory.Gruppe,
                IsPublicToParish = true,
                RecurrencePattern = RecurrencePattern.MonthlyNthWeekday,
                RecurrenceUntil = seriesEnd,
                CreatedByUserId = kaltofen.Id
            },
            new CalendarEvent
            {
                GroupId = seniorenBibel.Id,
                Title = "Seniorentreff bei Kaffee & Kuchen",
                Description = "Vortrag, Gesprächsanstoß und gemütliches Beisammensein (Fahrdienst auf Wunsch).",
                Location = "Pfarrhaus, Dorstigstraße 5",
                StartLocal = new DateTime(2026, 12, 15, 9, 30, 0),
                EndLocal = new DateTime(2026, 12, 15, 11, 30, 0),
                Category = EventCategory.Gruppe,
                IsPublicToParish = true,
                RecurrencePattern = RecurrencePattern.BiWeekly,
                RecurrenceUntil = seriesEnd,
                CancelledDatesCsv = "2026-12-29",
                CreatedByUserId = glueer.Id
            },
            new CalendarEvent
            {
                GroupId = kochSpiele.Id,
                Title = "Gemeinsamer Koch- & Spieleabend im Advent",
                Description = "Kochen in der Gemeindeküche für alle von 14 bis 80 Jahren, danach Brett- und Kartenspiele.",
                Location = "Gemeindeküche, Dorstigstraße 5",
                StartLocal = new DateTime(2026, 12, 18, 18, 0, 0),
                EndLocal = new DateTime(2026, 12, 18, 20, 30, 0),
                Category = EventCategory.Gemeinde,
                IsPublicToParish = true,
                RecurrencePattern = RecurrencePattern.None,
                CreatedByUserId = admin.Id
            },
            new CalendarEvent
            {
                GroupId = posaunenchor.Id,
                Title = "„A Festival of Nine Lessons and Carols“",
                Description = "Nach Cambridger Vorbild verbinden Canzonetta-Kammerchor und Posaunenchor neun biblische Lesungen mit englischen Weihnachtschorälen, Bläsermusik und gemeinsamen Gesängen (Lebendiger Stötteritzer Adventskalender). Eintritt frei.",
                Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
                StartLocal = new DateTime(2026, 12, 19, 17, 0, 0),
                EndLocal = new DateTime(2026, 12, 19, 18, 30, 0),
                Category = EventCategory.Konzert,
                IsPublicToParish = true,
                RecurrencePattern = RecurrencePattern.None,
                CreatedByUserId = flesch.Id
            },
            new CalendarEvent
            {
                GroupId = seniorenBibel.Id,
                Title = "Bibelabend im Pfarrhaus",
                Description = "Gemeinsames Bibelgespräch mit Pfarrer Paul Glüer.",
                Location = "Pfarrhaus, Dorstigstraße 5",
                StartLocal = new DateTime(2027, 1, 7, 19, 0, 0),
                EndLocal = new DateTime(2027, 1, 7, 20, 0, 0),
                Category = EventCategory.Sitzung,
                IsPublicToParish = true,
                RecurrencePattern = RecurrencePattern.MonthlyNthWeekday,
                RecurrenceUntil = seriesEnd,
                CreatedByUserId = glueer.Id
            },
            new CalendarEvent
            {
                GroupId = nachhaltigkeit.Id,
                Title = "Treffen Nachhaltigkeitsausschuss",
                Description = "Planung zu ökofairem Gemeindehaus, Energie und Schöpfungszeit.",
                Location = "Pfarrhaus, Dorstigstraße 5",
                StartLocal = new DateTime(2027, 1, 13, 19, 0, 0),
                EndLocal = new DateTime(2027, 1, 13, 20, 30, 0),
                Category = EventCategory.Sitzung,
                IsPublicToParish = true,
                RecurrencePattern = RecurrencePattern.MonthlyNthWeekday,
                RecurrenceUntil = seriesEnd,
                CreatedByUserId = member.Id
            },
            new CalendarEvent
            {
                Title = "Auftakt der Stötteritzer Sommerkonzerte 2027",
                Description = "Beginn der beliebten Konzertreihe (Mai bis September) mit Klassik, Jazz, Weltmusik und Klezmer.",
                Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
                StartLocal = new DateTime(2027, 5, 8, 17, 0, 0),
                EndLocal = new DateTime(2027, 5, 8, 18, 30, 0),
                Category = EventCategory.Konzert,
                IsPublicToParish = true,
                RecurrencePattern = RecurrencePattern.None,
                CreatedByUserId = apel.Id
            }
        );

        // Gottesdienste in der Marienkirche Leipzig-Stötteritz (Dezember 2026 – Januar 2027)
        var gd0612 = new WorshipService
        {
            Title = "Gottesdienst mit Abendmahl und Kindergottesdienst",
            LiturgicalDay = "2. Sonntag im Advent",
            StartLocal = new DateTime(2026, 12, 6, 10, 0, 0),
            EndLocal = new DateTime(2026, 12, 6, 11, 0, 0),
            Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
            HasCommunion = true,
            HasChurchCoffee = true,
            SpecialFeatures = "Parallel Kindergottesdienst",
            OfferingPurpose = "Eigene Gemeinde & Kirchenmusik",
            Assignments =
            [
                new ServiceAssignment { RoleType = ServiceRoleType.Pfarrperson, AssignedUserId = kaltofen.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Musik, AssignedGroupId = kantoreichor.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Kirchner, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Lektor, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Kindergottesdienst, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Kirchenkaffee, AllowSelfSignup = true, Status = AssignmentStatus.Open }
            ]
        };

        var gd1312 = new WorshipService
        {
            Title = "Festgottesdienst – Kirchweih, mit Kindergottesdienst",
            LiturgicalDay = "3. Sonntag im Advent · Kirchweih",
            StartLocal = new DateTime(2026, 12, 13, 10, 0, 0),
            EndLocal = new DateTime(2026, 12, 13, 11, 0, 0),
            Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
            HasChurchCoffee = true,
            SpecialFeatures = "Kirchweihfest & parallel Kindergottesdienst",
            OfferingPurpose = "Erhalt der Marienkirche Stötteritz",
            Assignments =
            [
                new ServiceAssignment { RoleType = ServiceRoleType.Pfarrperson, AssignedUserId = glueer.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Musik, AssignedGroupId = posaunenchor.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Lektor, AssignedUserId = member.Id, AllowSelfSignup = true, Status = AssignmentStatus.Assigned },
                new ServiceAssignment { RoleType = ServiceRoleType.Kirchner, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Kindergottesdienst, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Kirchenkaffee, AllowSelfSignup = true, Status = AssignmentStatus.Open }
            ]
        };

        var gd2012 = new WorshipService
        {
            Title = "Gottesdienst zum 4. Advent",
            LiturgicalDay = "4. Sonntag im Advent",
            StartLocal = new DateTime(2026, 12, 20, 10, 0, 0),
            EndLocal = new DateTime(2026, 12, 20, 11, 0, 0),
            Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
            SpecialFeatures = "Kammermusik im Advent",
            OfferingPurpose = "Brot für die Welt",
            Assignments =
            [
                new ServiceAssignment { RoleType = ServiceRoleType.Pfarrperson, AssignedUserId = kaltofen.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Musik, AssignedGroupId = floetenquartett.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Kirchner, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Lektor, AllowSelfSignup = true, Status = AssignmentStatus.Open }
            ]
        };

        var gd2412a = new WorshipService
        {
            Title = "Christvesper mit Krippenspiel",
            LiturgicalDay = "Heiligabend",
            StartLocal = new DateTime(2026, 12, 24, 15, 0, 0),
            EndLocal = new DateTime(2026, 12, 24, 16, 0, 0),
            Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
            IsFamilyService = true,
            SpecialFeatures = "Krippenspiel & Kurrende",
            OfferingPurpose = "Brot für die Welt",
            Assignments =
            [
                new ServiceAssignment { RoleType = ServiceRoleType.Pfarrperson, AssignedUserId = kaltofen.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Musik, AssignedGroupId = kurrende.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Kirchner, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Technik, AllowSelfSignup = true, Status = AssignmentStatus.Open, Notes = "Mikrofone für Krippenspiel" }
            ]
        };

        var gd2412b = new WorshipService
        {
            Title = "Festliche Christvesper an Heiligabend",
            LiturgicalDay = "Heiligabend",
            StartLocal = new DateTime(2026, 12, 24, 17, 0, 0),
            EndLocal = new DateTime(2026, 12, 24, 18, 0, 0),
            Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
            SpecialFeatures = "Bläser- und Chormusik",
            OfferingPurpose = "Brot für die Welt",
            Assignments =
            [
                new ServiceAssignment { RoleType = ServiceRoleType.Pfarrperson, AssignedUserId = glueer.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Musik, AssignedGroupId = posaunenchor.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Kirchner, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Lektor, AllowSelfSignup = true, Status = AssignmentStatus.Open }
            ]
        };

        var gd2512 = new WorshipService
        {
            Title = "Weihnachtsgottesdienst in St. Nikolai (Christfest I)",
            LiturgicalDay = "1. Weihnachtstag",
            StartLocal = new DateTime(2026, 12, 25, 10, 0, 0),
            EndLocal = new DateTime(2026, 12, 25, 11, 0, 0),
            Location = "Nikolaikirche Leipzig (Nikolaikirchhof 3)",
            HasCommunion = true,
            SpecialFeatures = "Gemeinsamer Leipziger Weihnachtsgottesdienst",
            Assignments =
            [
                new ServiceAssignment { RoleType = ServiceRoleType.Pfarrperson, AssignedUserId = kaltofen.Id, AllowSelfSignup = false, Status = AssignmentStatus.Assigned, Notes = "Gemeinde-Hinweis laut Kalender" }
            ]
        };

        var gd3112 = new WorshipService
        {
            Title = "Gottesdienst zum Altjahresabend mit Abendmahl",
            LiturgicalDay = "Altjahresabend",
            StartLocal = new DateTime(2026, 12, 31, 17, 0, 0),
            EndLocal = new DateTime(2026, 12, 31, 18, 0, 0),
            Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
            HasCommunion = true,
            SpecialFeatures = "Orgelmusik zum Jahreswechsel",
            Assignments =
            [
                new ServiceAssignment { RoleType = ServiceRoleType.Pfarrperson, AssignedUserId = kaltofen.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Musik, AssignedUserId = apel.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Kirchner, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Lektor, AllowSelfSignup = true, Status = AssignmentStatus.Open }
            ]
        };

        var gd0301 = new WorshipService
        {
            Title = "Bläsergottesdienst zur Jahreslosung",
            LiturgicalDay = "2. Sonntag nach dem Christfest",
            StartLocal = new DateTime(2027, 1, 3, 10, 0, 0),
            EndLocal = new DateTime(2027, 1, 3, 11, 0, 0),
            Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
            HasChurchCoffee = true,
            SpecialFeatures = "Gestaltet vom Posaunenchor Stötteritz",
            Assignments =
            [
                new ServiceAssignment { RoleType = ServiceRoleType.Pfarrperson, AssignedUserId = glueer.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Musik, AssignedGroupId = posaunenchor.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Lektor, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Kirchenkaffee, AllowSelfSignup = true, Status = AssignmentStatus.Open }
            ]
        };

        var gd1001 = new WorshipService
        {
            Title = "Familiengottesdienst mit Taufe",
            LiturgicalDay = "1. Sonntag nach Epiphanias",
            StartLocal = new DateTime(2027, 1, 10, 10, 0, 0),
            EndLocal = new DateTime(2027, 1, 10, 11, 15, 0),
            Location = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
            HasBaptism = true,
            IsFamilyService = true,
            HasChurchCoffee = true,
            SpecialFeatures = "Mit Gemeindeband „#Hashtag“ & Kindergottesdienst",
            Assignments =
            [
                new ServiceAssignment { RoleType = ServiceRoleType.Pfarrperson, AssignedUserId = glueer.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Musik, AssignedGroupId = hashtagBand.Id, AllowSelfSignup = false, Status = AssignmentStatus.Confirmed },
                new ServiceAssignment { RoleType = ServiceRoleType.Kirchner, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Lektor, AllowSelfSignup = true, Status = AssignmentStatus.Open },
                new ServiceAssignment { RoleType = ServiceRoleType.Kirchenkaffee, AllowSelfSignup = true, Status = AssignmentStatus.Open }
            ]
        };

        db.WorshipServices.AddRange(gd0612, gd1312, gd2012, gd2412a, gd2412b, gd2512, gd3112, gd0301, gd1001);

        // Wiki-Seiten & Live-Mitbringlisten
        var kirchweihWiki = new WikiPage
        {
            Slug = "buffet-kirchweih-stoetteritz",
            Title = "Buffet & Kirchenkaffee zum Kirchweihfest (13.12.)",
            Category = "Feste & Aktionen",
            EnableBuffetList = true,
            BuffetTitle = "Mitbring-Buffet & Helferliste nach dem Kirchweihgottesdienst",
            UpdatedByUserId = admin.Id,
            MarkdownContent = """
                ## Kirchweihfest der Marienkirche am 3. Advent

                Im Anschluss an den **Festgottesdienst (13.12.2026, 10:00 Uhr)** laden wir herzlich ins Pfarrhaus (Dorstigstraße 5) zu Kaffee, Stollen und herzhaften Kleinigkeiten ein.

                ### Hinweise
                - Fairtrade-Kaffee und Tee stellt der Nachhaltigkeitsausschuss bereit.
                - Kuchen und Salate können ab **09:30 Uhr** in der Pfarrhausküche abgegeben werden.
                - Bitte kurze Notiz ergänzen, falls etwas vegan, vegetarisch oder nussfrei ist.
                """
        };

        var carolsWiki = new WikiPage
        {
            Slug = "nine-lessons-and-carols",
            Title = "Vorbereitung: A Festival of Nine Lessons and Carols (19.12.)",
            Category = "Kirchenmusik & Konzerte",
            EnableBuffetList = true,
            BuffetTitle = "Helfer- & Punschliste für den 19.12.",
            UpdatedByUserId = apel.Id,
            MarkdownContent = """
                ## Lebendiger Stötteritzer Adventskalender in der Marienkirche

                Am **Samstag, 19. Dezember 2026 um 17:00 Uhr** gestalten der Canzonetta-Kammerchor und unser Posaunenchor die traditionelle Adventsfeier mit neun Lesungen und Weihnachtschorälen.

                - **16:00 Uhr**: Aufbau der Notenpulte und Kerzenanzünden in der Marienkirche
                - **17:00 Uhr**: Beginn (*Eintritt frei, Spende erbeten*)
                - **Danach**: Warmer Punsch und Begegnung vor dem Portal
                """
        };

        var kirchnerWiki = new WikiPage
        {
            Slug = "kirchner-leitfaden-marienkirche",
            Title = "Leitfaden für Kirchner & Lektoren in der Marienkirche",
            Category = "Gottesdienst",
            EnableBuffetList = false,
            UpdatedByUserId = kaltofen.Id,
            MarkdownContent = """
                ## Checkliste für den Sonntagsgottesdienst (10:00 Uhr)

                1. **09:15 Uhr**: Marienkirche (Lochmannstraße 1) aufschließen, Beleuchtung und Heizung prüfen, Altarkerzen anzünden.
                2. **09:30 Uhr**: Liednummern stecken und Mikrofone für Pfarrperson, Lektorat und Ensembles testen.
                3. **Kindergottesdienst**: Raum im Pfarrhaus vorbereiten; die Kinder starten gemeinsam in der Kirche und gehen nach dem Eingangslied rüber.
                4. **Bei Abendmahl**: Kelche, Hostien und Traubensaft auf dem Altar bereitstellen.
                """
        };

        var posaunenWiki = new WikiPage
        {
            Slug = "posaunenchor-repertoire",
            Title = "Proben- & Einsatzplan Posaunenchor Stötteritz",
            Category = "Gruppen-Wiki",
            GroupId = posaunenchor.Id,
            EnableBuffetList = true,
            BuffetTitle = "Aufbau & Notenpulte für die kommenden Einsätze",
            UpdatedByUserId = flesch.Id,
            MarkdownContent = """
                ## Einsätze im Dezember 2026 & Januar 2027

                - **13.12.2026, 10:00 Uhr**: Kirchweihfest in der Marienkirche
                - **19.12.2026, 17:00 Uhr**: Nine Lessons and Carols (gemeinsam mit Canzonetta-Kammerchor)
                - **24.12.2026, 17:00 Uhr**: Christvesper in der Marienkirche
                - **03.01.2027, 10:00 Uhr**: Bläsergottesdienst zur Jahreslosung
                """
        };

        db.WikiPages.AddRange(kirchweihWiki, carolsWiki, kirchnerWiki, posaunenWiki);
        await db.SaveChangesAsync();

        db.WikiRevisions.AddRange(
            new WikiRevision { WikiPageId = kirchweihWiki.Id, MarkdownContent = kirchweihWiki.MarkdownContent, Summary = "Kirchweih-Buffet angelegt", EditedByUserId = admin.Id },
            new WikiRevision { WikiPageId = carolsWiki.Id, MarkdownContent = carolsWiki.MarkdownContent, Summary = "Ablauf 19.12. ergänzt", EditedByUserId = apel.Id },
            new WikiRevision { WikiPageId = kirchnerWiki.Id, MarkdownContent = kirchnerWiki.MarkdownContent, Summary = "Ablauf Marienkirche", EditedByUserId = kaltofen.Id },
            new WikiRevision { WikiPageId = posaunenWiki.Id, MarkdownContent = posaunenWiki.MarkdownContent, Summary = "Winter-Einsätze", EditedByUserId = flesch.Id }
        );

        db.WikiBuffetItems.AddRange(
            new WikiBuffetItem { WikiPageId = kirchweihWiki.Id, ItemName = "Christstollen oder Gebäckplatte", ClaimedByUserId = kaltofen.Id, ClaimedByDisplayName = kaltofen.DisplayName, DietaryOrHelperNote = "mit Rosinen", SortOrder = 1 },
            new WikiBuffetItem { WikiPageId = kirchweihWiki.Id, ItemName = "Blechkuchen (Apfel oder Quark)", SortOrder = 2 },
            new WikiBuffetItem { WikiPageId = kirchweihWiki.Id, ItemName = "Herzhafte Häppchen / Laugenstangen", ClaimedByUserId = member.Id, ClaimedByDisplayName = member.DisplayName, DietaryOrHelperNote = "vegetarisch", SortOrder = 3 },
            new WikiBuffetItem { WikiPageId = kirchweihWiki.Id, ItemName = "Fairtrade-Kaffee kochen (ab 09:30 Uhr)", SortOrder = 4 },
            new WikiBuffetItem { WikiPageId = kirchweihWiki.Id, ItemName = "Tische & Geschirr im Pfarrhaus herrichten", ClaimedByUserId = admin.Id, ClaimedByDisplayName = admin.DisplayName, SortOrder = 5 },
            new WikiBuffetItem { WikiPageId = carolsWiki.Id, ItemName = "Programmhefte an den Eingängen verteilen", SortOrder = 1 },
            new WikiBuffetItem { WikiPageId = carolsWiki.Id, ItemName = "Altar- und Fensterkerzen anzünden", ClaimedByUserId = admin.Id, ClaimedByDisplayName = admin.DisplayName, SortOrder = 2 },
            new WikiBuffetItem { WikiPageId = carolsWiki.Id, ItemName = "2 Thermoskannen Kinderpunsch mitbringen", SortOrder = 3 },
            new WikiBuffetItem { WikiPageId = posaunenWiki.Id, ItemName = "Notenpulte & Pultleuchten für 19.12. aufbauen", ClaimedByUserId = flesch.Id, ClaimedByDisplayName = flesch.DisplayName, SortOrder = 1 },
            new WikiBuffetItem { WikiPageId = posaunenWiki.Id, ItemName = "Chormappen für den 03.01. sortieren", SortOrder = 2 }
        );

        // Chat-Kanäle (öffentlich + 1 Kanal pro Gruppe)
        var generalChat = new ChatChannel { Slug = "allgemein", Name = "# allgemein", Topic = "Neuigkeiten & Fragen in der Marienkirchgemeinde Leipzig-Stötteritz" };
        var konzerteChat = new ChatChannel { Slug = "stoetteritzer-konzerte", Name = "# stötteritzer-konzerte", Topic = "Adventskonzert, Nine Lessons and Carols & Sommerkonzerte" };
        var mitfahrChat = new ChatChannel { Slug = "mitfahrgelegenheiten", Name = "# mitfahrgelegenheiten", Topic = "Fahrgemeinschaften zu Gottesdiensten & Seniorentreff" };

        db.ChatChannels.AddRange(generalChat, konzerteChat, mitfahrChat);

        var groupChannels = new Dictionary<int, ChatChannel>();
        foreach (var grp in allGroups)
        {
            var ch = new ChatChannel
            {
                Slug = $"gruppe-{grp.Id}",
                Name = grp.Name,
                Topic = $"Gruppenchat: {grp.Name}",
                GroupId = grp.Id
            };
            groupChannels[grp.Id] = ch;
            db.ChatChannels.Add(ch);
        }

        await db.SaveChangesAsync();

        db.ChatMessages.AddRange(
            new ChatMessage { ChannelId = generalChat.Id, SenderUserId = kaltofen.Id, Content = "Herzlich willkommen im neuen Gemeindeportal der Marienkirche Leipzig-Stötteritz! Hier koordinieren wir Dienste, Gruppen und Feste.", SentAt = DateTime.UtcNow.AddHours(-8) },
            new ChatMessage { ChannelId = generalChat.Id, SenderUserId = admin.Id, Content = "Für den Kirchweihgottesdienst am 13.12. werden noch Helferinnen für Kirchenkaffee und Kindergottesdienst sowie Beiträge auf der Buffet-Liste im Wiki gesucht.", SentAt = DateTime.UtcNow.AddHours(-4) },
            new ChatMessage { ChannelId = konzerteChat.Id, SenderUserId = apel.Id, Content = "Am Samstag, 05.12. um 16:00 Uhr steigt unser großes Adventskonzert (Bach BWV 62 & Vivaldi Gloria) – wir freuen uns über Werbung im Freundeskreis!", SentAt = DateTime.UtcNow.AddHours(-3) },
            new ChatMessage { ChannelId = groupChannels[posaunenchor.Id].Id, SenderUserId = flesch.Id, Content = "Liebe Bläserinnen und Bläser, nächste Probe ist Montag 18:00 Uhr im Pfarrhaus – wir üben u. a. die Sätze für Nine Lessons and Carols am 19.12.", SentAt = DateTime.UtcNow.AddHours(-2) },
            new ChatMessage { ChannelId = groupChannels[hashtagBand.Id].Id, SenderUserId = member.Id, Content = "Donnerstag 19:30 Uhr Probe im Gemeindehaus – wer bringt ein zweites Klinkenkabel für die Akustikgitarre mit?", SentAt = DateTime.UtcNow.AddHours(-1) }
        );

        await db.SaveChangesAsync();

        await CmsSeeder.SeedAsync(db, userManager, contentRootPath);
        await KirchenvorstandSeeder.SeedAsync(db, userManager);
    }

    private static async Task ActivateDemoUsersAsync(ApplicationDbContext db, bool activate = true)
    {
        var demoUsers = await db.Users
            .Where(user => user.Email != null && user.Email.EndsWith("@kirchgemeinde.local"))
            .ToListAsync();

        foreach (var user in demoUsers)
        {
            user.IsActive = activate;
        }

        if (demoUsers.Count > 0)
        {
            await db.SaveChangesAsync();
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string displayName,
        string phone,
        bool phoneVisible,
        string bio,
        string[] roles)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                DisplayName = displayName,
                PhoneNumber = phone,
                PhoneVisibleToMembers = phoneVisible,
                Bio = bio,
                EmailConfirmed = true,
                IsActive = true
            };
            var res = await userManager.CreateAsync(user, "Gemeinde2026!");
            if (!res.Succeeded)
            {
                throw new InvalidOperationException($"Seed-User {email} konnte nicht erstellt werden: {string.Join(", ", res.Errors.Select(e => e.Description))}");
            }
        }

        foreach (var role in roles)
        {
            if (!await userManager.IsInRoleAsync(user, role))
            {
                await userManager.AddToRoleAsync(user, role);
            }
        }

        return user;
    }
}
