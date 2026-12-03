namespace GemeindeApp.Infrastructure.Services;

public sealed record OnboardingCapabilities(
    bool IsAdmin,
    bool CanPlanWorship,
    bool CanEditCms,
    bool CanAccessKirchenvorstand)
{
    public static OnboardingCapabilities MemberOnly { get; } = new(false, false, false, false);
}

public sealed record OnboardingStep(
    string Title,
    string Body,
    string Tip,
    string Route,
    string NavHighlightHref);

public sealed record OnboardingTopic(
    string Key,
    string Icon,
    string Title,
    string ShortDescription,
    string? RoleBadge,
    Func<OnboardingCapabilities, bool> IsVisibleFor,
    IReadOnlyList<OnboardingStep> Steps);

public static class OnboardingCatalog
{
    public static IReadOnlyList<OnboardingTopic> AllTopics { get; } =
    [
        new OnboardingTopic(
            Key: "portal-home",
            Icon: "🏠",
            Title: "Mein Gemeindeleben",
            ShortDescription: "Dein persönlicher Überblick über anstehende Dienste, Gruppen und Termine.",
            RoleBadge: null,
            IsVisibleFor: _ => true,
            Steps:
            [
                new OnboardingStep(
                    Title: "Willkommen auf deiner Startseite",
                    Body: "Unter „Mein Gemeindeleben“ siehst du nach dem Anmelden sofort das Wichtigste: deine nächsten Gottesdienst-Dienste, anstehende Termine deiner Gruppen und schnelle Einstiege in die wichtigsten Bereiche.",
                    Tip: "Über „Öffentliche Webseite“ ganz oben im Menü kannst du jederzeit zur Gemeinde-Webseite wechseln.",
                    Route: "/portal",
                    NavHighlightHref: "/portal"),
                new OnboardingStep(
                    Title: "Navigation am PC und Smartphone",
                    Body: "Links findest du alle Bereiche des Portals – geordnet nach Gemeindeleben und Zusammenarbeit. Auf dem Smartphone erreichst du die wichtigsten Seiten direkt über die untere Leiste und alles Weitere über „☰ Menü“.",
                    Tip: "Diese Einführung kannst du jederzeit pausieren und später unter „🧭 Einführung & Hilfe“ genau hier fortsetzen.",
                    Route: "/portal",
                    NavHighlightHref: "/portal")
            ]),

        new OnboardingTopic(
            Key: "gottesdienste",
            Icon: "⛪",
            Title: "Gottesdienste & Dienste",
            ShortDescription: "Gottesdienste im Blick behalten und freie Dienste direkt übernehmen.",
            RoleBadge: null,
            IsVisibleFor: _ => true,
            Steps:
            [
                new OnboardingStep(
                    Title: "Alle Gottesdienste & offene Dienste",
                    Body: "Hier findest du alle kommenden Gottesdienste samt Uhrzeit, Ort und benötigten Diensten (z. B. Lektor, Kirchner, Kirchenkaffee oder Technik).",
                    Tip: "Freie Dienste sind deutlich markiert – so siehst du sofort, wo noch eine helfende Hand gebraucht wird.",
                    Route: "/gottesdienste",
                    NavHighlightHref: "/gottesdienste"),
                new OnboardingStep(
                    Title: "Dienste übernehmen oder abgeben",
                    Body: "Mit einem Klick kannst du einen freien Dienst übernehmen. Falls dir später etwas dazwischenkommt, kannst du ihn hier genauso einfach wieder freigeben, damit jemand anderes einspringen kann.",
                    Tip: "Deine übernommenen Dienste erscheinen automatisch auch auf deiner Startseite unter „Mein Gemeindeleben“.",
                    Route: "/gottesdienste",
                    NavHighlightHref: "/gottesdienste")
            ]),

        new OnboardingTopic(
            Key: "gruppen",
            Icon: "🎵",
            Title: "Gruppen & Kreise",
            ShortDescription: "Chören, Kreisen und Teams beitreten und Gruppentermine verwalten.",
            RoleBadge: null,
            IsVisibleFor: _ => true,
            Steps:
            [
                new OnboardingStep(
                    Title: "Gruppen entdecken & beitreten",
                    Body: "Ob Chor, Hauskreis oder Vorbereitungsteam: Offenen Gruppen kannst du direkt beitreten. Bei geschlossenen Gruppen sendest du eine Beitrittsanfrage an die Gruppenleitung.",
                    Tip: "Einige interne Gruppen sind nur auf Einladung zugänglich – dort fügt dich die Leitung direkt hinzu.",
                    Route: "/gruppen",
                    NavHighlightHref: "/gruppen"),
                new OnboardingStep(
                    Title: "Proben, Termine & Zu-/Absagen",
                    Body: "In jeder Gruppe siehst du alle kommenden Treffen und Probenserien. Dort kannst du direkt zu- oder absagen, damit die Gruppenleitung gut planen kann.",
                    Tip: "Jede Gruppe hat außerdem einen eigenen Gruppen-Chat und bei Bedarf eigene Wiki-Seiten.",
                    Route: "/gruppen",
                    NavHighlightHref: "/gruppen")
            ]),

        new OnboardingTopic(
            Key: "kalender",
            Icon: "📅",
            Title: "Terminkalender & Handy-Abo",
            ShortDescription: "Monatsansicht filtern und Termine per .ics-Abo aufs Smartphone holen.",
            RoleBadge: null,
            IsVisibleFor: _ => true,
            Steps:
            [
                new OnboardingStep(
                    Title: "Alle Termine im Überblick",
                    Body: "Der Terminkalender vereint Gottesdienste und Gruppentermine in einer übersichtlichen Monatsansicht. Du kannst gezielt nach deinen eigenen Gruppen oder allen Terminen filtern.",
                    Tip: "Klicke auf einen Termin, um Details zu sehen oder direkt deine Teilnahme zu bestätigen.",
                    Route: "/kalender",
                    NavHighlightHref: "/kalender"),
                new OnboardingStep(
                    Title: "Persönlicher Kalender fürs Smartphone",
                    Body: "Auf der Kalender-Seite findest du deinen persönlichen .ics-Abo-Link. Damit erscheinen Gemeindetermine und deine Gruppenproben automatisch in Apple Kalender, Google Kalender oder Outlook.",
                    Tip: "Änderungen an Terminen werden über das Kalender-Abo automatisch auf deinem Handy aktualisiert.",
                    Route: "/kalender",
                    NavHighlightHref: "/kalender")
            ]),

        new OnboardingTopic(
            Key: "wiki",
            Icon: "📝",
            Title: "Wiki & Mitbringlisten",
            ShortDescription: "Gemeindewissen nachschlagen, gemeinsam pflegen und Buffetlisten nutzen.",
            RoleBadge: null,
            IsVisibleFor: _ => true,
            Steps:
            [
                new OnboardingStep(
                    Title: "Gemeindewissen an einem Ort",
                    Body: "Im Wiki sammeln wir Abläufe, Checklisten und hilfreiche Hinweise rund um das Gemeindeleben. Du kannst Artikel lesen, nach Stichworten suchen und gemeinsam aktuell halten.",
                    Tip: "Frühere Versionen einer Seite bleiben im Verlauf erhalten – du kannst also nichts aus Versehen unwiderruflich kaputtmachen.",
                    Route: "/wiki",
                    NavHighlightHref: "/wiki"),
                new OnboardingStep(
                    Title: "Mitbring- & Buffetlisten für Feste",
                    Body: "Für Gemeindefeste oder Kirchenkaffee lassen sich direkt auf Wiki-Seiten Mitbringlisten führen. Trage einfach ein, was du beisteuerst – alle sehen sofort, was schon abgedeckt ist.",
                    Tip: "So vermeiden wir fünf Kartoffelsalate und keinen Kuchen.",
                    Route: "/wiki",
                    NavHighlightHref: "/wiki")
            ]),

        new OnboardingTopic(
            Key: "chat",
            Icon: "💬",
            Title: "Gemeinde-Chat",
            ShortDescription: "Kurze Abstimmungen im Gemeindechat und in den Gruppenkanälen.",
            RoleBadge: null,
            IsVisibleFor: _ => true,
            Steps:
            [
                new OnboardingStep(
                    Title: "Gemeindechat & Gruppenkanäle",
                    Body: "Im Chat tauschst du dich unkompliziert mit der ganzen Gemeinde oder in den privaten Kanälen deiner Gruppen aus – ganz ohne externe Messenger-Nummern austauschen zu müssen.",
                    Tip: "Die kleine Zahl neben „Gemeinde-Chat“ im Menü zeigt dir sofort, wie viele ungelesene Nachrichten warten.",
                    Route: "/chat",
                    NavHighlightHref: "/chat"),
                new OnboardingStep(
                    Title: "Direkt antworten & auf dem Laufenden bleiben",
                    Body: "Du kannst gezielt auf einzelne Nachrichten antworten, damit Diskussionen übersichtlich bleiben. Neue Nachrichten erscheinen live, ohne dass du die Seite neu laden musst.",
                    Tip: "Wichtige Beschlüsse oder dauerhafte Infos gehören ins Wiki – der Chat ist ideal für schnelle Absprachen.",
                    Route: "/chat",
                    NavHighlightHref: "/chat")
            ]),

        new OnboardingTopic(
            Key: "mitglieder",
            Icon: "👥",
            Title: "Mitglieder & Datenschutz",
            ShortDescription: "Kontakte finden und im eigenen Profil die Privatsphäre steuern.",
            RoleBadge: null,
            IsVisibleFor: _ => true,
            Steps:
            [
                new OnboardingStep(
                    Title: "Mitgliederverzeichnis",
                    Body: "Unter „Mitglieder“ findest du die Personen deiner Gemeinde, kannst nach Namen suchen und siehst, wer in welchen Gruppen aktiv ist.",
                    Tip: "Kontaktdaten sind nur für angemeldete Gemeindemitglieder sichtbar – niemals öffentlich im Internet.",
                    Route: "/mitglieder",
                    NavHighlightHref: "/mitglieder"),
                new OnboardingStep(
                    Title: "Dein Profil & Datenschutz-Einstellungen",
                    Body: "Unten links in der Seitenleiste (oder im mobilen Menü) öffnest du dein Profil. Dort pflegst du deinen Namen, deine Telefonnummer und legst selbst fest, ob deine Nummer für andere Mitglieder sichtbar sein darf.",
                    Tip: "Du kannst deine Datenschutzeinstellung jederzeit mit einem Klick wieder ändern.",
                    Route: "/profil",
                    NavHighlightHref: "/profil")
            ]),

        new OnboardingTopic(
            Key: "tickets",
            Icon: "🎫",
            Title: "Tickets & Ideen",
            ShortDescription: "Fehler melden, Verbesserungsvorschläge einreichen und Rückmeldungen verfolgen.",
            RoleBadge: null,
            IsVisibleFor: _ => true,
            Steps:
            [
                new OnboardingStep(
                    Title: "Ideen teilen oder Fehler melden",
                    Body: "Dir fällt ein Fehler im Portal auf oder du hast einen Wunsch für eine neue Funktion? Unter „Tickets & Ideen“ kannst du beides in wenigen Sekunden erfassen.",
                    Tip: "Du siehst dort auch alle Tickets anderer Mitglieder – so kannst du schauen, ob eine Idee schon eingereicht wurde.",
                    Route: "/tickets",
                    NavHighlightHref: "/tickets"),
                new OnboardingStep(
                    Title: "Status verfolgen & kommentieren",
                    Body: "Deine eigenen Tickets kannst du jederzeit bearbeiten. Bei Rückfragen vom Admin-Team kannst du direkt im Ticket antworten und den aktuellen Bearbeitungsstatus verfolgen.",
                    Tip: "Gib bei Fehlermeldungen gern den betroffenen Bereich an – das hilft beim schnellen Beheben.",
                    Route: "/tickets",
                    NavHighlightHref: "/tickets")
            ]),

        new OnboardingTopic(
            Key: "gottesdienst-planer",
            Icon: "📋",
            Title: "Gottesdienst-Planung",
            ShortDescription: "Neue Gottesdienste anlegen, Dienste definieren und Besetzungen koordinieren.",
            RoleBadge: "Gottesdienst-Planer",
            IsVisibleFor: cap => cap.CanPlanWorship,
            Steps:
            [
                new OnboardingStep(
                    Title: "Neue Gottesdienste anlegen",
                    Body: "Mit deiner Rolle als Gottesdienst-Planer kannst du auf der Gottesdienste-Seite neue Termine anlegen, Orte und Themen pflegen sowie die benötigten Dienste definieren.",
                    Tip: "Lege wiederkehrende Dienste wie Lektor, Kirchner und Kirchenkaffee direkt beim Erstellen mit an.",
                    Route: "/gottesdienste",
                    NavHighlightHref: "/gottesdienste"),
                new OnboardingStep(
                    Title: "Dienste gezielt besetzen",
                    Body: "Neben der Selbst-Eintragung durch Mitglieder kannst du Dienste auch direkt bestimmten Personen oder Gruppen zuweisen und offene Lücken rechtzeitig schließen.",
                    Tip: "Änderungen werden sofort im Portal und in den Kalender-Abos sichtbar.",
                    Route: "/gottesdienste",
                    NavHighlightHref: "/gottesdienste")
            ]),

        new OnboardingTopic(
            Key: "kirchenvorstand",
            Icon: "🏛️",
            Title: "Kirchenvorstand",
            ShortDescription: "KV-Sitzungen, Protokoll-Abnahme und das geschützte KV-Wiki nutzen.",
            RoleBadge: "Kirchenvorstand",
            IsVisibleFor: cap => cap.CanAccessKirchenvorstand,
            Steps:
            [
                new OnboardingStep(
                    Title: "KV-Sitzungen & Aufgaben",
                    Body: "Unter „KV-Sitzungen“ planst du kommende Sitzungen, weist Andacht und Protokollführung zu und pflegst Entwürfe gemeinsam bis zur Freigabe.",
                    Tip: "Dieser gesamte Bereich ist ausschließlich für Mitglieder des Kirchenvorstands und Admins sichtbar.",
                    Route: "/kirchenvorstand/sitzungen",
                    NavHighlightHref: "/kirchenvorstand/sitzungen"),
                new OnboardingStep(
                    Title: "Abgenommene Protokolle & KV-Wiki",
                    Body: "Freigegebene Protokolle findest du dauerhaft archiviert unter „Abgenommene Protokolle“. Für interne Unterlagen und Beschlusssammlungen steht euch zusätzlich das geschützte „KV-Wiki“ zur Verfügung.",
                    Tip: "Ältere Entwurfsstände eines Protokolls bleiben über den Versionsverlauf nachvollziehbar.",
                    Route: "/kirchenvorstand/protokolle",
                    NavHighlightHref: "/kirchenvorstand/protokolle")
            ]),

        new OnboardingTopic(
            Key: "cms",
            Icon: "🧩",
            Title: "Webseite pflegen (CMS)",
            ShortDescription: "Öffentliche Seiten, Aktuelles, Gemeindebriefe und Kontakte bearbeiten.",
            RoleBadge: "Redakteur",
            IsVisibleFor: cap => cap.CanEditCms,
            Steps:
            [
                new OnboardingStep(
                    Title: "Seiten, Bausteine & WYSIWYG-Editor",
                    Body: "Unter „Seiten & Bausteine“ gestaltest du die öffentliche Webseite mit klaren Inhaltsbausteinen, optionaler rechter Seitenleiste und dem komfortablen Rich-Text-Editor.",
                    Tip: "Bilder wählst du direkt aus der integrierten Mediathek aus – so bleiben alle Dateien sauber organisiert.",
                    Route: "/cms/seiten",
                    NavHighlightHref: "/cms/seiten"),
                new OnboardingStep(
                    Title: "Aktuelles, Gemeindebrief & Kontakte",
                    Body: "Neuigkeiten pflegst du unter „Aktuelles & News“, Predigten und Gemeindebrief-PDFs (mit automatischer Titelbild-Vorschau) unter „Predigten & Brief“ sowie Ansprechpartner mit Profilbild unter „Kontakte & Medien“.",
                    Tip: "Über „🌐 Öffentliche Webseite“ oben im Menü kannst du deine Änderungen sofort live prüfen.",
                    Route: "/cms/publikationen",
                    NavHighlightHref: "/cms/publikationen")
            ]),

        new OnboardingTopic(
            Key: "admin",
            Icon: "🛡️",
            Title: "Verwaltung & Backups",
            ShortDescription: "Benutzer einladen, Rollen vergeben, Mails prüfen und Backups verwalten.",
            RoleBadge: "Admin",
            IsVisibleFor: cap => cap.IsAdmin,
            Steps:
            [
                new OnboardingStep(
                    Title: "Benutzer, Einladungen & Rollen",
                    Body: "Unter „Benutzer & Einladungen“ lädst du neue Gemeindemitglieder ein, vergibst Rollen (z. B. Gottesdienst-Planer, Kirchenvorstand, Redakteur) und verwaltest aktive Zugänge.",
                    Tip: "Sobald jemand eine neue Rolle erhält, erscheinen die passenden Hilfethemen automatisch als „Neu“ unter „🧭 Einführung & Hilfe“.",
                    Route: "/admin/benutzer",
                    NavHighlightHref: "/admin/benutzer"),
                new OnboardingStep(
                    Title: "Backups, Restore & Ticket-Steuerung",
                    Body: "Unter „Backups & Restore“ erstellst du vollständige Sicherungen von Datenbank und Medien, lädst sie herunter oder stellst sie sicher wieder her. Im Ticket-Bereich kannst du zudem Prioritäten setzen und Status aktualisieren.",
                    Tip: "Es werden automatisch die letzten 5 Sicherungen vorgehalten; vor jedem Restore entsteht zusätzlich eine Sicherheitskopie.",
                    Route: "/admin/backups",
                    NavHighlightHref: "/admin/backups")
            ])
    ];

    public static IReadOnlyList<OnboardingTopic> GetTopicsFor(OnboardingCapabilities capabilities)
        => AllTopics.Where(t => t.IsVisibleFor(capabilities)).ToList();

    public static OnboardingTopic? FindTopic(string? key, OnboardingCapabilities capabilities)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        return AllTopics.FirstOrDefault(t =>
            string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase)
            && t.IsVisibleFor(capabilities));
    }
}
