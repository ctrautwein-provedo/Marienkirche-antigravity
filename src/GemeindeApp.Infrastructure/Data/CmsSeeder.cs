using System.Text;
using GemeindeApp.Core.Authorization;
using GemeindeApp.Core.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GemeindeApp.Infrastructure.Data;

public static class CmsSeeder
{
    public static async Task SeedAsync(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        string? contentRootPath = null)
    {
        // Grant Redakteur role to editorial seed accounts
        foreach (var email in new[] { "admin@kirchgemeinde.local", "pfarramt@kirchgemeinde.local", "musik@kirchgemeinde.local" })
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user is not null && !await userManager.IsInRoleAsync(user, AppRoles.Redakteur))
            {
                await userManager.AddToRoleAsync(user, AppRoles.Redakteur);
            }
        }

        if (!string.IsNullOrWhiteSpace(contentRootPath))
        {
            EnsureSamplePdfExists(contentRootPath);
            await SyncImportedMediaAssetsAsync(db, contentRootPath);
            await SyncImportedContactPhotosAsync(db, contentRootPath);
        }

        if (await db.CmsPages.AnyAsync())
        {
            return;
        }

        var adminUser = await userManager.FindByEmailAsync("admin@kirchgemeinde.local");

        // 1. Zentrale Kontakte
        db.CmsContacts.AddRange(
            new CmsContactPerson
            {
                Name = "Ev.-Luth. Pfarramt Leipzig-Stötteritz",
                RoleTitle = "Gemeindebüro & allgemeine Auskünfte",
                Department = "Pfarramt",
                Phone = "0341 / 862 16 46",
                Email = "kg.leipzig_stoetteritz@evlks.de",
                OfficeHours = "Dienstag & Donnerstag 09:00 – 12:00 Uhr, Dienstag 15:00 – 18:00 Uhr",
                Address = "Dorstigstraße 5, 04299 Leipzig",
                SortOrder = 1
            },
            new CmsContactPerson
            {
                Name = "Pfarrerin Friederike Kaltofen",
                RoleTitle = "Pfarrerin (Gottesdienste, Taufe, Seelsorge, Kinder)",
                Department = "Seelsorge",
                Phone = "0341 / 861 23 01",
                Email = "friederike.kaltofen@evlks.de",
                OfficeHours = "Gespräche nach Vereinbarung",
                Address = "Dorstigstraße 5, 04299 Leipzig",
                SortOrder = 2
            },
            new CmsContactPerson
            {
                Name = "Pfarrer Paul Glüer",
                RoleTitle = "Pfarrer (Gottesdienste, Trauung, Konfirmation, Junge Gemeinde)",
                Department = "Seelsorge",
                Phone = "0341 / 861 23 02",
                Email = "paul.glueer@evlks.de",
                OfficeHours = "Gespräche nach Vereinbarung",
                Address = "Dorstigstraße 5, 04299 Leipzig",
                SortOrder = 3
            },
            new CmsContactPerson
            {
                Name = "Kantor Reimar Apel",
                RoleTitle = "Kirchenmusik, Chöre, Kurrende & Sommerkonzerte",
                Department = "Kirchenmusik",
                Phone = "0341 / 861 23 03",
                Email = "kantor@marienkirche-leipzig.de",
                Address = "Dorstigstraße 5, 04299 Leipzig",
                SortOrder = 4
            },
            new CmsContactPerson
            {
                Name = "Evangelischer Kindergarten Stötteritz",
                RoleTitle = "Integrative Kindertagesstätte der Marienkirchgemeinde",
                Department = "Kita",
                Phone = "0341 / 862 16 46",
                Email = "kita@marienkirche-leipzig.de",
                OfficeHours = "Montag bis Freitag 06:30 – 17:00 Uhr",
                Address = "Sommerfelder Straße, 04299 Leipzig",
                SortOrder = 5
            },
            new CmsContactPerson
            {
                Name = "Friedhofsverwaltung Stötteritzer Friedhof",
                RoleTitle = "Grabstätten, Beisetzungen & Gedenken",
                Department = "Friedhof",
                Phone = "0341 / 862 16 46",
                Email = "friedhof@marienkirche-leipzig.de",
                OfficeHours = "Über das Pfarramt nach Terminvereinbarung",
                Address = "Stötteritzer Friedhof, 04299 Leipzig",
                SortOrder = 6
            }
        );

        // 2. Die 6 Zielgruppen-Hauptseiten (in exakt abgestimmter Reihenfolge)
        var p1 = new CmsPage
        {
            Slug = "gottesdienst-und-kirche",
            NavTitle = "Gottesdienst & Kirche",
            Title = "Gottesdienst feiern & Kirche entdecken",
            Subtitle = "Jeden Sonntag um 10:00 Uhr laden wir herzlich in unsere Barockkirche von 1702/03 ein – offen für Neugierige, Gäste und Stammgäste.",
            HeroBadge = "Sonntags 10:00 Uhr · Lochmannstraße 1",
            AudienceQuestion = "„Wann ist Gottesdienst – und kann ich einfach vorbeikommen?“",
            IconEmoji = "⛪",
            PrimaryCtaText = "Nächste Gottesdienste ansehen",
            PrimaryCtaUrl = "#gottesdienste-live",
            SecondaryCtaText = "Unsere Barockkirche (1702/03)",
            SecondaryCtaUrl = "/seite/barockkirche-fluegelaltar",
            ShowInMainNav = true,
            SortOrder = 1,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        var p2 = new CmsPage
        {
            Slug = "begegnung-und-engagement",
            NavTitle = "Begegnung & Engagement",
            Title = "Gemeinschaft erleben im Stadtteil",
            Subtitle = "Ob Kreativgruppe „Einfallspinsel“, Seniorentreff mit Fahrdienst, Kochen, Bibelabend oder Nachhaltigkeit: Hier finden Sie Anschluss.",
            HeroBadge = "Offene Kreise im Pfarrhaus, Dorstigstraße 5",
            AudienceQuestion = "„Wo lerne ich Menschen in Stötteritz kennen oder kann mit anpacken?“",
            IconEmoji = "🤝",
            PrimaryCtaText = "Alle Gruppen entdecken",
            PrimaryCtaUrl = "#gruppen-live",
            SecondaryCtaText = "Aktuelles im Stadtteil",
            SecondaryCtaUrl = "/aktuelles",
            ShowInMainNav = true,
            SortOrder = 2,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        var p3 = new CmsPage
        {
            Slug = "konzerte-und-musik",
            NavTitle = "Konzerte & Musik",
            Title = "Kirchenmusik, Konzerte & Ensembles",
            Subtitle = "Von den Stötteritzer Sommerkonzerten und Adventskantaten bis zu Kantoreichor, Posaunenchor, Kurrende und Band „#Hashtag“.",
            HeroBadge = "Klassik, Jazz, Bläsermusik & junge Band",
            AudienceQuestion = "„Wann ist das nächste Konzert – oder wo kann ich mitsingen & spielen?“",
            IconEmoji = "🎶",
            PrimaryCtaText = "Kommende Konzerte",
            PrimaryCtaUrl = "#konzerte-live",
            SecondaryCtaText = "Ensembles zum Mitmachen",
            SecondaryCtaUrl = "#ensembles-live",
            ShowInMainNav = true,
            SortOrder = 3,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        var p4 = new CmsPage
        {
            Slug = "familie-kita-und-jugend",
            NavTitle = "Familie, Kita & Jugend",
            Title = "Für Kinder, Jugendliche & Familien",
            Subtitle = "Wachsen, Fragen stellen, Musik machen und Freunde finden – von unserem Kindergarten in der Sommerfelder Straße bis zur Jungen Gemeinde.",
            HeroBadge = "Kita · Kalles Freunde · Christenlehre · Konfi · JG",
            AudienceQuestion = "„Was gibt es für mein Kind, Teenager und junge Familien?“",
            IconEmoji = "🌱",
            PrimaryCtaText = "Zum Kindergarten",
            PrimaryCtaUrl = "/seite/kindergarten",
            SecondaryCtaText = "Angebote für Kinder & Jugend",
            SecondaryCtaUrl = "#jugend-live",
            ShowInMainNav = true,
            SortOrder = 4,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        var p5 = new CmsPage
        {
            Slug = "lebenswege-und-friedhof",
            NavTitle = "Lebenswege & Friedhof",
            Title = "Begleitung an den Wendepunkten des Lebens",
            Subtitle = "In Momenten großer Freude, bei wichtigen Fragen oder im Trauerfall stehen wir Ihnen unkompliziert und einfühlsam zur Seite.",
            HeroBadge = "Taufe · Konfirmation · Trauung · Seelsorge · Friedhof",
            AudienceQuestion = "„Wir planen Taufe oder Hochzeit – oder brauchen Hilfe im Trauerfall.“",
            IconEmoji = "🕊️",
            PrimaryCtaText = "Direkt zum Pfarramt",
            PrimaryCtaUrl = "#kontakt-lebenswege",
            SecondaryCtaText = "Stötteritzer Friedhof",
            SecondaryCtaUrl = "/seite/stoetteritzer-friedhof",
            ShowInMainNav = true,
            SortOrder = 5,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        var p6 = new CmsPage
        {
            Slug = "ueber-uns-und-unterstuetzen",
            NavTitle = "Über uns & Unterstützen",
            Title = "Unsere Kirchgemeinde, Gremien & Unterstützung",
            Subtitle = "Alles über den Kirchenvorstand, den aktuellen Gemeindebrief, Kirchgeld, Spenden und den Zugang zum Mitgliederportal.",
            HeroBadge = "Dorstigstraße 5 · 04299 Leipzig-Stötteritz",
            AudienceQuestion = "„Wie erreiche ich das Pfarramt, lese den Gemeindebrief oder spende?“",
            IconEmoji = "✨",
            PrimaryCtaText = "Zum Gemeindebrief",
            PrimaryCtaUrl = "/gemeindebrief",
            SecondaryCtaText = "Spenden & Kirchgeld",
            SecondaryCtaUrl = "#spenden-box",
            ShowInMainNav = true,
            SortOrder = 6,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        db.CmsPages.AddRange(p1, p2, p3, p4, p5, p6);
        await db.SaveChangesAsync();

        // 3. Unterseiten für vertiefende Themen
        var subKirche = new CmsPage
        {
            Slug = "barockkirche-fluegelaltar",
            NavTitle = "Barockkirche & Flügelaltar",
            Title = "Die Marienkirche: Barockbau & spätgotischer Flügelaltar",
            Subtitle = "Das älteste Gebäude im Leipziger Ortsteil Stötteritz – 1702/03 erbaut, mit einem einzigartigen Triptychon um 1480.",
            HeroBadge = "Architektur & Kunstgeschichte",
            IconEmoji = "🏛️",
            ParentPageId = p1.Id,
            ShowInMainNav = false,
            SortOrder = 1,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        var subKita = new CmsPage
        {
            Slug = "kindergarten",
            NavTitle = "Kindergarten (Sommerfelder Str.)",
            Title = "Evangelischer Kindergarten Sommerfelder Straße",
            Subtitle = "Ein Haus für alle Kinder – gelebte Integration, christliche Werte im Alltag und enge Zusammenarbeit mit den Familien.",
            HeroBadge = "Sommerfelder Straße · 04299 Leipzig",
            IconEmoji = "🧸",
            ParentPageId = p4.Id,
            ShowInMainNav = false,
            SortOrder = 1,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        var subTaufe = new CmsPage
        {
            Slug = "taufe",
            NavTitle = "Taufe",
            Title = "Taufe in der Marienkirche",
            Subtitle = "Ja zum Leben, Ja zum Segen – ob als Kind, Jugendlicher oder Erwachsener.",
            HeroBadge = "Lebensbegleitung",
            IconEmoji = "💧",
            ParentPageId = p5.Id,
            ShowInMainNav = false,
            SortOrder = 1,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        var subTrauung = new CmsPage
        {
            Slug = "trauung",
            NavTitle = "Kirchliche Trauung",
            Title = "Heiraten & Gottes Segen für Ihre Ehe",
            Subtitle = "Unsere lichtdurchflutete barocke Saalkirche bietet einen festlichen und persönlichen Rahmen für Ihre Trauung.",
            HeroBadge = "Lebensbegleitung",
            IconEmoji = "💍",
            ParentPageId = p5.Id,
            ShowInMainNav = false,
            SortOrder = 2,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        var subFriedhof = new CmsPage
        {
            Slug = "stoetteritzer-friedhof",
            NavTitle = "Bestattung & Friedhof",
            Title = "Trauerfall, Bestattung & Stötteritzer Friedhof",
            Subtitle = "Würdevoller Abschied, seelsorgerliche Begleitung für Angehörige und Informationen zu unserem gemeindeeigenen Friedhof.",
            HeroBadge = "Stötteritzer Friedhof",
            IconEmoji = "🕯️",
            ParentPageId = p5.Id,
            ShowInMainNav = false,
            SortOrder = 3,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        var subSeelsorge = new CmsPage
        {
            Slug = "seelsorge-kircheneintritt",
            NavTitle = "Seelsorge & Kircheneintritt",
            Title = "Seelsorge, Gespräch & (Wieder-)Eintritt",
            Subtitle = "Ein offenes Ohr in schwierigen Zeiten und unkomplizierte Wege zurück oder neu in die evangelische Kirche.",
            HeroBadge = "Vertraulich & persönlich",
            IconEmoji = "🤲",
            ParentPageId = p5.Id,
            ShowInMainNav = false,
            SortOrder = 4,
            IsPublished = true,
            UpdatedByUserId = adminUser?.Id
        };

        db.CmsPages.AddRange(subKirche, subKita, subTaufe, subTrauung, subFriedhof, subSeelsorge);
        await db.SaveChangesAsync();

        // 4. Blöcke für die Haupt- und Unterseiten
        db.CmsBlocks.AddRange(
            // --- Pillar 1: Gottesdienst & Kirche ---
            new CmsBlock
            {
                CmsPageId = p1.Id,
                BlockType = CmsBlockType.LiveFeed,
                Heading = "Die nächsten Gottesdienste",
                Subheading = "Alle Termine werden direkt aus dem Gottesdienstplan der Gemeinde aktualisiert.",
                PayloadJson = CmsPayloadSerializer.Serialize(new LiveFeedPayloadDto(CmsLiveFeedKind.UpcomingWorship, 5)),
                SortOrder = 1
            },
            new CmsBlock
            {
                CmsPageId = p1.Id,
                BlockType = CmsBlockType.RichTextAndImage,
                Heading = "Neu bei uns? – So läuft ein Sonntag ab",
                Subheading = "Herzlich willkommen, ganz ohne Vorwissen",
                MarkdownBody = """
                    Sie müssen weder Mitglied sein noch jedes Lied kennen, um bei uns mitzufeiern:

                    - **Beginn:** Meist **sonntags um 10:00 Uhr** in der Marienkirche (Lochmannstraße 1).
                    - **Für Kinder:** Außer in den Schulferien startet parallel unser **Kindergottesdienst** – die Kinder beginnen gemeinsam in der Kirche und gehen nach dem ersten Lied ins Pfarrhaus hinüber.
                    - **Kirchenkaffee:** An vielen Sonntagen bleiben wir nach dem Segen auf eine Tasse Fairtrade-Kaffee und gute Gespräche zusammen.
                    - **Morgenlob & Andacht:** Freitags um 08:30 Uhr laden wir zu einem ruhigen halbstündigen Start in den Tag ein.
                    """,
                SortOrder = 2
            },
            new CmsBlock
            {
                CmsPageId = p1.Id,
                BlockType = CmsBlockType.TeaserCards,
                Heading = "Kirche & Worte zum Weiterlesen",
                PayloadJson = CmsPayloadSerializer.Serialize<List<TeaserCardDto>>(
                [
                    new("Barockkirche & Flügelaltar (1480)", "Entdecken Sie die Baugeschichte von 1702/03, unseren Kanzelaltar und das spätgotische Triptychon.", "/seite/barockkirche-fluegelaltar", "Sehenswert"),
                    new("Predigten & Impulse nachlesen", "Ausgewählte Predigten von Pfarrerin Kaltofen und Pfarrer Glüer zum Nachlesen.", "/predigten", "Archiv"),
                    new("Sie sind bereits Gemeindemitglied?", "Im internen Portal können Sie sich für Lektoren-, Kirchner- oder Kirchenkaffee-Dienste eintragen.", "/portal", "Mitglieder")
                ]),
                SortOrder = 3
            },

            // --- Pillar 2: Begegnung & Engagement ---
            new CmsBlock
            {
                CmsPageId = p2.Id,
                BlockType = CmsBlockType.LiveFeed,
                Heading = "Kreise, Gesprächsrunden & Engagement",
                Subheading = "Von Seniorentreff (mit bestellbarem Fahrdienst) über Kreativgruppe „Einfallspinsel“ bis zum Nachhaltigkeitsausschuss.",
                PayloadJson = CmsPayloadSerializer.Serialize(new LiveFeedPayloadDto(CmsLiveFeedKind.GroupsCommunityAndCare, 10)),
                SortOrder = 1
            },
            new CmsBlock
            {
                CmsPageId = p2.Id,
                BlockType = CmsBlockType.RichTextAndImage,
                Heading = "Dreieckspartnerschaft mit Tansania & Hannover-Marienwerder",
                MarkdownBody = """
                    Unsere Gemeinde pflegt seit vielen Jahren eine lebendige Partnerschaft gemeinsam mit der Kirchengemeinde **Hannover-Marienwerder** und unseren Partnerregionen in **Tansania (u. a. Arushachini-Chemchem am Kilimanjaro)**.

                    Gegenseitige Besuche, Jugendbegegnungen und konkrete Projektunterstützung verbinden uns über Kontinente hinweg.
                    """,
                SortOrder = 2
            },
            new CmsBlock
            {
                CmsPageId = p2.Id,
                BlockType = CmsBlockType.FaqAccordion,
                Heading = "Gut zu wissen für neue Teilnehmende",
                PayloadJson = CmsPayloadSerializer.Serialize<List<FaqItemDto>>(
                [
                    new("Wie funktioniert der Fahrdienst zum Seniorentreff?", "Unser Seniorentreff findet in der Regel alle 14 Tage vormittags bei Kaffee, Kuchen und Vortrag im Pfarrhaus statt. Wenn Sie nicht mehr gut zu Fuß sind, melden Sie sich bitte vorab im Pfarramt (Tel. 0341 / 862 16 46) – wir organisieren gern einen Fahrdienst."),
                    new("Muss ich bei kreativen Gruppen wie „Einfallspinsel“ oder der Kochgruppe Vorkenntnisse mitbringen?", "Nein! Beide Gruppen leben von der Freude am gemeinsamen Ausprobieren und Austausch. Kommen Sie einfach unverbindlich vorbei."),
                    new("Wie kann ich im Nachhaltigkeitsausschuss mitmachen?", "Der Nachhaltigkeitsausschuss ist eine offene Gruppe rund um Bewahrung der Schöpfung, Energie und ökofaire Beschaffung. Im Mitgliederportal können Sie mit einem Klick beitreten oder uns direkt ansprechen.")
                ]),
                SortOrder = 3
            },

            // --- Pillar 3: Konzerte & Musik ---
            new CmsBlock
            {
                CmsPageId = p3.Id,
                BlockType = CmsBlockType.LiveFeed,
                Heading = "Kommende Konzerte & musikalische Höhepunkte",
                Subheading = "Live aus unserem Veranstaltungskalender – der Eintritt zu Gemeindekonzerten ist in der Regel frei (um Spende wird gebeten).",
                PayloadJson = CmsPayloadSerializer.Serialize(new LiveFeedPayloadDto(CmsLiveFeedKind.UpcomingConcerts, 6)),
                SortOrder = 1
            },
            new CmsBlock
            {
                CmsPageId = p3.Id,
                BlockType = CmsBlockType.LiveFeed,
                Heading = "Unsere Chöre, Band & Ensembles zum Mitmachen",
                Subheading = "Mitsingen, Blasen oder Akustikmusik: Neue Stimmen und Instrumente sind herzlich willkommen.",
                PayloadJson = CmsPayloadSerializer.Serialize(new LiveFeedPayloadDto(CmsLiveFeedKind.GroupsMusic, 8)),
                SortOrder = 2
            },
            new CmsBlock
            {
                CmsPageId = p3.Id,
                BlockType = CmsBlockType.RichTextAndImage,
                Heading = "Stötteritzer Sommerkonzerte & Orgeltradition",
                MarkdownBody = """
                    Über die Stadtteilgrenzen hinaus bekannt ist unsere Konzertreihe der **Stötteritzer Sommerkonzerte** (von Mai bis September) mit einem vielfältigen Programm aus Klassik, Jazz, Weltmusik, Klezmer und Kabarett.

                    Die Orgeltradition unserer Kirche reicht bis ins 18. Jahrhundert zurück – Instrumente von Schweinefleisch, Müller, Michel und Jehmlich prägen bis heute das Klangbild der Marienkirche.
                    """,
                SortOrder = 3
            },
            new CmsBlock
            {
                CmsPageId = p3.Id,
                BlockType = CmsBlockType.ContactCards,
                Heading = "Ansprechpartner Kirchenmusik",
                PayloadJson = CmsPayloadSerializer.Serialize(new ContactBlockPayloadDto("Kirchenmusik")),
                SortOrder = 4
            },

            // --- Pillar 4: Familie, Kita & Jugend ---
            new CmsBlock
            {
                CmsPageId = p4.Id,
                BlockType = CmsBlockType.TeaserCards,
                Heading = "Für jedes Alter das passende Angebot",
                PayloadJson = CmsPayloadSerializer.Serialize<List<TeaserCardDto>>(
                [
                    new("Kindergarten Sommerfelder Straße", "Integrative Kita mit warmherziger Begleitung, Anmeldung und Einblicken in den Kita-Alltag.", "/seite/kindergarten", "Kita"),
                    new("Kalles Freunde & Kindergottesdienst", "Samstagvormittag mit Handpuppe Kalle oder sonntags parallel zum 10-Uhr-Gottesdienst.", "#jugend-live", "Kinder"),
                    new("Christenlehre & Kurrende", "Wöchentliche Gruppen für 1.–6. Klasse mit Geschichten, Singen, Musical und Spielen.", "#jugend-live", "Schulalter"),
                    new("Konfirmandenzeit & Junge Gemeinde", "Gemeinsame Abende, Fragen an den Glauben und Freizeiten für Jugendliche.", "#jugend-live", "Jugend")
                ]),
                SortOrder = 1
            },
            new CmsBlock
            {
                CmsPageId = p4.Id,
                BlockType = CmsBlockType.LiveFeed,
                Heading = "Kinder- & Jugendgruppen im Überblick",
                PayloadJson = CmsPayloadSerializer.Serialize(new LiveFeedPayloadDto(CmsLiveFeedKind.GroupsYouth, 6)),
                SortOrder = 2
            },
            new CmsBlock
            {
                CmsPageId = p4.Id,
                BlockType = CmsBlockType.ContactCards,
                Heading = "Kontakt für Kita & Jugendarbeit",
                PayloadJson = CmsPayloadSerializer.Serialize(new ContactBlockPayloadDto("Kita")),
                SortOrder = 3
            },

            // --- Pillar 5: Lebenswege & Friedhof ---
            new CmsBlock
            {
                CmsPageId = p5.Id,
                BlockType = CmsBlockType.TeaserCards,
                Heading = "Wobei dürfen wir Sie begleiten?",
                PayloadJson = CmsPayloadSerializer.Serialize<List<TeaserCardDto>>(
                [
                    new("Taufe", "Segen für Ihr Kind – oder Ihre eigene Taufe als Jugendlicher oder Erwachsener.", "/seite/taufe", "Segen"),
                    new("Kirchliche Trauung", "Feiern Sie Ihre Liebe mit Gottes Segen in unserer barocken Marienkirche.", "/seite/trauung", "Hochzeit"),
                    new("Bestattung & Stötteritzer Friedhof", "Einfühlsame Begleitung im Trauerfall und Infos zu Grabstätten auf unserem Friedhof.", "/seite/stoetteritzer-friedhof", "Trauerfall"),
                    new("Seelsorge & Kircheneintritt", "Vertrauliche Gespräche und unkomplizierter Weg zum (Wieder-)Eintritt.", "/seite/seelsorge-kircheneintritt", "Gespräch")
                ]),
                SortOrder = 1
            },
            new CmsBlock
            {
                CmsPageId = p5.Id,
                BlockType = CmsBlockType.ContactCards,
                Heading = "Ihre Ansprechpartner im Pfarramt & auf dem Friedhof",
                Subheading = "Rufen Sie uns einfach an oder schreiben Sie uns – wir nehmen uns Zeit für Ihr Anliegen.",
                PayloadJson = CmsPayloadSerializer.Serialize(new ContactBlockPayloadDto(null)),
                SortOrder = 2
            },

            // --- Pillar 6: Über uns & Unterstützen ---
            new CmsBlock
            {
                CmsPageId = p6.Id,
                BlockType = CmsBlockType.RichTextAndImage,
                Heading = "Kirchenvorstand & Gemeindeleitung",
                MarkdownBody = """
                    Die Marienkirchgemeinde Leipzig-Stötteritz wird von einem gewählten, ehrenamtlich arbeitenden **Kirchenvorstand** gemeinsam mit den Pfarrpersonen geleitet. Er trägt Verantwortung für das geistliche Leben, das Personal, die Finanzen sowie den Erhalt von Barockkirche, Pfarrhaus, Kindergarten und Friedhof.
                    """,
                SortOrder = 1
            },
            new CmsBlock
            {
                CmsPageId = p6.Id,
                BlockType = CmsBlockType.DonationBox,
                Heading = "Spenden & Kirchgeld",
                Subheading = "Mit Ihrer Unterstützung erhalten Sie unsere historische Kirche, lebendige Kirchenmusik und Jugendarbeit.",
                PayloadJson = CmsPayloadSerializer.Serialize(new DonationPayloadDto(
                    Recipient: "Ev.-Luth. Marienkirchgemeinde Leipzig-Stötteritz",
                    Iban: "DE00 8605 5592 0000 0000 00 (Bitte aktuelle Bankverbindung im Pfarramt erfragen)",
                    Bic: "WELADE8LXXX",
                    Purpose: "Spende / Kirchgeld Marienkirche Stötteritz",
                    Note: "Für eine Spendenquittung geben Sie bitte Ihren Namen und Ihre Anschrift im Verwendungszweck an.")),
                SortOrder = 2
            },
            new CmsBlock
            {
                CmsPageId = p6.Id,
                BlockType = CmsBlockType.CalloutBanner,
                Heading = "Digitaler Gemeindebrief & Mitgliederportal",
                Subheading = "Lesen Sie die aktuelle Ausgabe als PDF oder wechseln Sie als Gemeindemitglied direkt ins interne Mitmach-Portal.",
                PayloadJson = CmsPayloadSerializer.Serialize(new CalloutPayloadDto("Zum Gemeindebrief & Abo", "/gemeindebrief")),
                SortOrder = 3
            },
            new CmsBlock
            {
                CmsPageId = p6.Id,
                BlockType = CmsBlockType.ContactCards,
                Heading = "Kontakt & Öffnungszeiten des Pfarramts",
                PayloadJson = CmsPayloadSerializer.Serialize(new ContactBlockPayloadDto("Pfarramt")),
                SortOrder = 4
            },

            // --- Subpage: Barockkirche & Flügelaltar ---
            new CmsBlock
            {
                CmsPageId = subKirche.Id,
                BlockType = CmsBlockType.RichTextAndImage,
                Heading = "Das älteste Gebäude in Stötteritz",
                MarkdownBody = """
                    Die heutige Marienkirche wurde **1702/03** als barocke, einschiffige Saalkirche errichtet – dabei wurden Reste der Nordwand einer noch älteren mittelalterlichen Dorfkirche integriert.

                    ### Kunsthistorische Schätze im Inneren
                    - **Spätgotischer Flügelaltar (um 1480):** Über dem Altartisch befindet sich ein wertvolles Triptychon aus dem Umkreis von Hans Pleydenwurff – das bedeutendste Werk spätgotischer Tafelmalerei in Leipzig.
                    - **Umlaufende Emporen & barocker Kanzelaltar:** Schaffen eine helle, einladende Atmosphäre für Gottesdienste und Konzerte.
                    - **Orgelbaugeschichte:** Instrumente von Schweinefleisch, Müller, Michel und Jehmlich prägten das musikalische Leben über drei Jahrhunderte.
                    """,
                SortOrder = 1
            },

            // --- Subpage: Kindergarten ---
            new CmsBlock
            {
                CmsPageId = subKita.Id,
                BlockType = CmsBlockType.RichTextAndImage,
                Heading = "Integrativer Kindergarten in der Sommerfelder Straße",
                MarkdownBody = """
                    In unserem evangelischen Kindergarten legen wir großen Wert auf die **Integration aller Kinder**, vertrauensvolle Zusammenarbeit mit den Eltern und ein warmes Miteinander im Kirchenjahr.

                    - **Standort:** Sommerfelder Straße, 04299 Leipzig-Stötteritz
                    - **Anmeldung:** Über das Kita-Portal der Stadt Leipzig sowie nach persönlicher Absprache mit unserer Kita-Leitung.
                    - **Verbindung zur Gemeinde:** Regelmäßige kleine Andachten, Erntedank, Martinsfest und Auftritte bei Familiengottesdiensten.
                    """,
                SortOrder = 1
            },
            new CmsBlock
            {
                CmsPageId = subKita.Id,
                BlockType = CmsBlockType.ContactCards,
                Heading = "Kontakt zur Kita",
                PayloadJson = CmsPayloadSerializer.Serialize(new ContactBlockPayloadDto("Kita")),
                SortOrder = 2
            },

            // --- Subpage: Taufe ---
            new CmsBlock
            {
                CmsPageId = subTaufe.Id,
                BlockType = CmsBlockType.FaqAccordion,
                Heading = "Häufige Fragen zur Taufe",
                PayloadJson = CmsPayloadSerializer.Serialize<List<FaqItemDto>>(
                [
                    new("Wann finden Taufen statt?", "Meist feiern wir Taufen direkt im Sonntagsgottesdienst um 10:00 Uhr gemeinsam mit der Gemeinde. Nach Absprache sind auch besondere Taufgottesdienste möglich."),
                    new("Was brauchen wir für das Taufgespräch?", "Melden Sie sich einfach frühzeitig im Pfarramt. Beim Taufgespräch besprechen Pfarrerin Kaltofen oder Pfarrer Glüer in Ruhe den Ablauf, den Taufspruch und Ihre Wünsche."),
                    new("Wer kann Patin oder Pate werden?", "Mindestens ein Pate sollte Mitglied einer christlichen Kirche (ACK) sein. Gerne beraten wir Sie individuell zu Ausnahmen und Möglichkeiten.")
                ]),
                SortOrder = 1
            },

            // --- Subpage: Trauung ---
            new CmsBlock
            {
                CmsPageId = subTrauung.Id,
                BlockType = CmsBlockType.RichTextAndImage,
                Heading = "Ihr Fest in der Marienkirche",
                MarkdownBody = """
                    Wir freuen uns, wenn Sie Ihren gemeinsamen Lebensweg unter Gottes Segen stellen möchten!

                    1. **Termin abstimmen:** Fragen Sie Ihren Wunschtermin möglichst frühzeitig im Pfarramt an.
                    2. **Traugespräch:** Gemeinsam gestalten wir Musik, Lesungen, Trauspruch und persönliche Akzente.
                    3. **Musikwünsche:** Auf Wunsch vermitteln wir Kontakt zu unserer Kirchenmusik oder Ensembles.
                    """,
                SortOrder = 1
            },

            // --- Subpage: Friedhof ---
            new CmsBlock
            {
                CmsPageId = subFriedhof.Id,
                BlockType = CmsBlockType.RichTextAndImage,
                Heading = "Begleitung im Trauerfall & Stötteritzer Friedhof",
                MarkdownBody = """
                    Wenn ein geliebter Mensch stirbt, ist vieles plötzlich zu bedenken. Unsere Pfarrpersonen stehen Ihnen für Aussegnung, Trauergespräch und kirchliche Bestattung bei.

                    Der gemeindeeigene **Stötteritzer Friedhof** ist ein ruhiger, grüner Ort des Gedenkens und der Hoffnung im Stadtteil.
                    """,
                SortOrder = 1
            },
            new CmsBlock
            {
                CmsPageId = subFriedhof.Id,
                BlockType = CmsBlockType.ContactCards,
                Heading = "Ansprechpartner für Friedhof & Trauerfall",
                PayloadJson = CmsPayloadSerializer.Serialize(new ContactBlockPayloadDto("Friedhof")),
                SortOrder = 2
            },

            // --- Subpage: Seelsorge & Kircheneintritt ---
            new CmsBlock
            {
                CmsPageId = subSeelsorge.Id,
                BlockType = CmsBlockType.RichTextAndImage,
                Heading = "Vertrauliche Seelsorge & (Wieder-)Eintritt",
                MarkdownBody = """
                    Manchmal tut ein vertrauliches Gespräch gut – bei Sorgen, Umbrüchen oder Glaubensfragen. Unsere Pfarrpersonen unterliegen der seelsorgerlichen Schweigepflicht.

                    **Eintritt oder Wiedereintritt:** Wenn Sie wieder oder neu in die evangelische Kirche eintreten möchten, genügt ein kurzes Gespräch im Pfarramt – unkompliziert und ohne Hürden.
                    """,
                SortOrder = 1
            }
        );

        // 5. Aktuelles (News mit optionalem Ablaufdatum)
        db.CmsNewsItems.AddRange(
            new CmsNewsItem
            {
                Slug = "adventskonzert-und-kirchweih-2026",
                Title = "Adventskonzert (05.12.) & Kirchweihfest (13.12.) in der Marienkirche",
                Summary = "Festliche Musik mit Bachs Kantate BWV 62 & Vivaldis Gloria sowie Kirchweihgottesdienst mit anschließendem Kirchenkaffee.",
                MarkdownContent = """
                    Der Dezember in Stötteritz steht ganz im Zeichen von Musik und Begegnung:

                    - **Samstag, 05.12.2026, 16:00 Uhr – Adventskonzert der Kirchgemeinde:** Chöre und Ensembles musizieren J. S. Bach (*Nun komm, der Heiden Heiland*) und Antonio Vivaldi (*Gloria*). Eintritt frei, um Spende wird gebeten.
                    - **Sonntag, 13.12.2026, 10:00 Uhr – Kirchweihfest:** Festgottesdienst mit dem Posaunenchor Stötteritz und anschließendem Kaffee und Stollen im Pfarrhaus.
                    """,
                PillarSlug = "konzerte-und-musik",
                AuthorName = "Kantor Reimar Apel",
                PublishedAtUtc = DateTime.UtcNow.AddDays(-2),
                ExpiresAtUtc = new DateTime(2026, 12, 20, 23, 59, 0, DateTimeKind.Utc),
                IsPinned = true,
                IsPublished = true
            },
            new CmsNewsItem
            {
                Slug = "nine-lessons-and-carols-2026",
                Title = "Lebendiger Adventskalender: A Festival of Nine Lessons and Carols",
                Summary = "Am 19. Dezember um 17:00 Uhr verbinden Canzonetta-Kammerchor und Posaunenchor neun Lesungen mit englischen Weihnachtschorälen.",
                MarkdownContent = """
                    Nach Cambridger Tradition laden wir am **Samstag, 19. Dezember 2026 um 17:00 Uhr** zu *Nine Lessons and Carols* in die Marienkirche ein.

                    Der Eintritt ist frei – im Anschluss gibt es warmen Punsch vor dem Portal.
                    """,
                PillarSlug = "konzerte-und-musik",
                AuthorName = "Pfarramt Stötteritz",
                PublishedAtUtc = DateTime.UtcNow.AddDays(-1),
                ExpiresAtUtc = new DateTime(2026, 12, 20, 22, 0, 0, DateTimeKind.Utc),
                IsPinned = false,
                IsPublished = true
            },
            new CmsNewsItem
            {
                Slug = "neues-gemeindeportal-und-webauftritt",
                Title = "Willkommen auf unserer neu gestalteten Webseite & im Mitgliederportal",
                Summary = "Übersichtlich nach Ihren Fragen geordnet – und für Gemeindeglieder direkt verknüpft mit Gruppen, Diensten und Chat.",
                MarkdownContent = """
                    Wir haben unseren Webauftritt neu strukturiert: Egal ob Sie Informationen zu Taufe und Friedhof suchen, Konzerttermine nachschlagen oder im Posaunenchor mitspielen möchten – alles ist direkt erreichbar.

                    Aktive Gemeindeglieder gelangen oben rechts über **Mitglieder-Login** direkt ins interne Mitmach-Portal.
                    """,
                PillarSlug = "ueber-uns-und-unterstuetzen",
                AuthorName = "Kirchenvorstand & Pfarramt",
                PublishedAtUtc = DateTime.UtcNow.AddHours(-12),
                ExpiresAtUtc = null,
                IsPinned = false,
                IsPublished = true
            }
        );

        // 6. Digitaler Gemeindebrief
        db.CmsNewsletterIssues.AddRange(
            new CmsNewsletterIssue
            {
                Title = "Gemeindebrief Advent & Weihnachten 2026 / Jahreswechsel 2027",
                IssueLabel = "Dezember 2026 – Februar 2027",
                Summary = "Alle Advents- und Weihnachtsgottesdienste, Konzerttermine, Rückblick auf die Tansania-Begegnung und Kreise in Stötteritz.",
                PdfUrl = "/medien/gemeindebrief-advent-2026.pdf",
                PeriodStart = new DateOnly(2026, 12, 1),
                PeriodEnd = new DateOnly(2027, 2, 28),
                PublishedDate = new DateOnly(2026, 11, 28),
                IsPublished = true
            },
            new CmsNewsletterIssue
            {
                Title = "Gemeindebrief Herbst 2026 (Erntedank & Schöpfungszeit)",
                IssueLabel = "September 2026 – November 2026",
                Summary = "Berichte aus dem Nachhaltigkeitsausschuss, unserem Kindergarten in der Sommerfelder Straße und der Jungen Gemeinde.",
                PdfUrl = "/medien/gemeindebrief-advent-2026.pdf",
                PeriodStart = new DateOnly(2026, 9, 1),
                PeriodEnd = new DateOnly(2026, 11, 30),
                PublishedDate = new DateOnly(2026, 9, 15),
                IsPublished = true
            }
        );

        // 7. Predigt- & Impuls-Archiv
        db.CmsSermons.AddRange(
            new CmsSermon
            {
                Slug = "2026-11-29-licht-im-advent",
                Title = "Wach werden für das Licht, das schon unterwegs ist",
                PreacherName = "Pfarrerin Friederike Kaltofen",
                BibleReference = "Römer 13, 11–14",
                LiturgicalOccasion = "1. Sonntag im Advent",
                ServiceDate = new DateOnly(2026, 11, 29),
                Summary = "Adventsimpuls über Hoffnung mitten in grauen Dezembertagen und offene Türen in unserer Nachbarschaft.",
                MarkdownContent = """
                    Liebe Gemeinde,

                    der erste Advent beginnt nicht mit fertigen Antworten, sondern mit einem Aufbruch im Dunkeln. Wenn morgens um acht in Stötteritz noch die Straßenlaternen brennen, zünden wir hier in der Marienkirche die erste Kerze an.

                    Paulus schreibt an die Gemeinde in Rom: *„Die Nacht ist vorgerückt, der Tag aber nahe herbeigekommen.“* Advent heißt: Wir müssen nicht alles selbst aus eigener Kraft hell machen. Wir dürfen damit rechnen, dass Gott uns entgegenkommt – auch mitten in unseren Fragen, Sorgen und vollen Terminkalendern.

                    Nehmen Sie diese ruhige Gewissheit mit in die neue Woche: Sie sind gesehen und begleitet.
                    """,
                IsPublished = true
            },
            new CmsSermon
            {
                Slug = "2026-11-22-hoffnung-ueber-die-zeit-hinaus",
                Title = "Getrost im Gedenken – was bleibt, wenn alles sich wandelt",
                PreacherName = "Pfarrer Paul Glüer",
                BibleReference = "Offenbarung 21, 1–5",
                LiturgicalOccasion = "Ewigkeitssonntag",
                ServiceDate = new DateOnly(2026, 11, 22),
                Summary = "Predigt zum Ewigkeitssonntag in der Marienkirche über Trauer, Erinnerung und die Verheißung des Neuen.",
                MarkdownContent = """
                    Liebe Schwestern und Brüder,

                    wenn wir heute auf dem Stötteritzer Friedhof und hier vor unserem alten Flügelaltar der Menschen gedenken, die uns im vergangenen Kirchenjahr vorausgegangen sind, dann stehen Schmerz und Dankbarkeit dicht beieinander.

                    Das Bild vom neuen Himmel und der neuen Erde wischt keine Träne leichtfertig weg – sondern verspricht, dass Gott selbst sie abwischen wird. Unsere Erinnerungen sind bei ihm gut aufgehoben.
                    """,
                IsPublished = true
            }
        );

        await db.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(contentRootPath))
        {
            await SyncImportedContactPhotosAsync(db, contentRootPath);
        }
    }

    private static async Task SyncImportedMediaAssetsAsync(ApplicationDbContext db, string contentRootPath)
    {
        var uploadsDir = Path.Combine(contentRootPath, "App_Data", "uploads");
        if (!Directory.Exists(uploadsDir)) return;

        var existingNames = (await db.CmsMediaAssets
            .AsNoTracking()
            .Select(m => m.FileName)
            .ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".svg" };
        var added = false;

        foreach (var filePath in Directory.GetFiles(uploadsDir, "mk-*"))
        {
            var fileName = Path.GetFileName(filePath);
            if (existingNames.Contains(fileName)) continue;

            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            if (!allowed.Contains(ext)) continue;

            var fi = new FileInfo(filePath);
            if (fi.Length <= 0) continue;

            var contentType = ext switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".svg" => "image/svg+xml",
                _ => "application/octet-stream"
            };

            var displayName = Path.GetFileNameWithoutExtension(fileName)
                .Replace("mk-", "", StringComparison.OrdinalIgnoreCase)
                .Replace('-', ' ');

            db.CmsMediaAssets.Add(new CmsMediaAsset
            {
                FileName = fileName,
                OriginalName = displayName + ext,
                ContentType = contentType,
                SizeBytes = fi.Length,
                Category = "Marienkirche-Import",
                AltText = displayName,
                UploadedAtUtc = fi.LastWriteTimeUtc
            });
            added = true;
        }

        if (added)
        {
            await db.SaveChangesAsync();
        }
    }

    private static async Task SyncImportedContactPhotosAsync(ApplicationDbContext db, string contentRootPath)
    {
        var uploadsDir = Path.Combine(contentRootPath, "App_Data", "uploads");
        if (!Directory.Exists(uploadsDir)) return;

        var contacts = await db.CmsContacts.Where(c => c.PhotoUrl == null || c.PhotoUrl == "").ToListAsync();
        if (contacts.Count == 0) return;

        (string Keyword, string FileName)[] mappings =
        [
            ("Kaltofen", "mk-kaltofen-friederike-2025-privat.jpg"),
            ("Glüer", "mk-paul-glueer.jpg"),
            ("Goldammer", "mk-anna-sylvia-goldammer.jpg"),
            ("Weiske", "mk-doroweiske.jpeg"),
            ("Didt", "mk-m-didt.jpg"),
            ("Grünthaler", "mk-marion-gruenthaler.jpg"),
            ("Kindergarten", "mk-marion-gruenthaler.jpg"),
            ("Pfarramt", "mk-doroweiske.jpeg"),
            ("Friedhof", "mk-dsc09694.jpg")
        ];

        var changed = false;
        foreach (var contact in contacts)
        {
            foreach (var (keyword, fileName) in mappings)
            {
                if (contact.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                    && File.Exists(Path.Combine(uploadsDir, fileName)))
                {
                    contact.PhotoUrl = $"/medien/{fileName}";
                    changed = true;
                    break;
                }
            }
        }

        if (changed)
        {
            await db.SaveChangesAsync();
        }
    }

    private static void EnsureSamplePdfExists(string contentRootPath)
    {
        var uploadsDir = Path.Combine(contentRootPath, "App_Data", "uploads");
        Directory.CreateDirectory(uploadsDir);
        var samplePdfPath = Path.Combine(uploadsDir, "gemeindebrief-advent-2026.pdf");
        if (File.Exists(samplePdfPath))
        {
            return;
        }

        // Minimal valid single-page PDF so downloads in the demo work out of the box
        const string pdfContent = """
            %PDF-1.4
            1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj
            2 0 obj << /Type /Pages /Kids [3 0 R] /Count 1 >> endobj
            3 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >> endobj
            4 0 obj << /Length 126 >>
            stream
            BT
            /F1 16 Tf
            50 760 Td
            (Gemeindebrief Advent 2026 - Marienkirche Leipzig-Stoetteritz) Tj
            /F1 11 Tf
            0 -30 Td
            (Beispiel-PDF aus dem Gemeinde-CMS. Laden Sie ueber /cms/publikationen Ihre eigene Ausgabe hoch.) Tj
            ET
            endstream
            endobj
            5 0 obj << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> endobj
            xref
            0 6
            0000000000 65535 f 
            0000000009 00000 n 
            0000000058 00000 n 
            0000000115 00000 n 
            0000000241 00000 n 
            0000000419 00000 n 
            trailer << /Size 6 /Root 1 0 R >>
            startxref
            487
            %%EOF
            """;

        File.WriteAllText(samplePdfPath, pdfContent, Encoding.ASCII);
    }
}
