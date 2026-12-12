import { CurrentUserContext } from "@/lib/types";

export interface OnboardingTopic {
  key: string;
  title: string;
  summary: string;
  route: string;
  steps: string[];
  roleRequired?: "worship" | "kv" | "approver" | "admin";
}

export const ONBOARDING_TOPICS: readonly OnboardingTopic[] = [
  {
    key: "uebersicht",
    title: "Mein Gemeindeleben (Übersicht)",
    summary: "Ihr persönlicher Einstieg mit dem nächsten Gottesdienst, offenen Diensten, Terminen und Aufgaben.",
    route: "/",
    steps: [
      "Auf der Startseite sehen Sie sofort den nächsten Gottesdienst sowie Dienste, die Sie mit einem Klick übernehmen können.",
      "Über die Suchleiste (⌘K / Strg+K) oben springen Sie jederzeit direkt zu Gruppen, Terminen, Listen oder Mitgliedern.",
      "Mit dem Sonne/Mond-Symbol in der Kopfzeile wechseln Sie nahtlos zwischen Light und Dark Mode.",
    ],
  },
  {
    key: "gottesdienste",
    title: "Liturgischer Plan & Gottesdienste",
    summary: "Dienste wie Kirchner, Lektor, Musik oder Kirchenkaffee einsehen und selbst übernehmen.",
    route: "/gottesdienste",
    steps: [
      "Wählen Sie im Bereich „Liturgischer Plan“ den Punkt „Gottesdienste“.",
      "Klicken Sie bei offenen Diensten auf „Übernehmen“, um sich einzutragen – oder geben Sie eigene Dienste rechtzeitig wieder frei.",
    ],
  },
  {
    key: "kalender",
    title: "Termine & .ics-Export",
    summary: "Monats- und Listenansicht aller Gemeinde- und Gruppentermine mit Zu-/Absagen.",
    route: "/kalender",
    steps: [
      "Unter „Termine“ wechseln Sie zwischen Monatsraster und Agenda-Liste und filtern nach Ihren Gruppen oder Kategorien.",
      "Geben Sie für einzelne Termine direkt Ihre Rückmeldung (Zusage / Vielleicht / Absage).",
      "Über „.ics Export“ abonnieren oder laden Sie Ihre Termine in Apple Kalender, Outlook oder Google Calendar.",
    ],
  },
  {
    key: "gruppen",
    title: "Gruppen & Kreise",
    summary: "Chöre, Posaunenchor, Ausschüsse, Junge Gemeinde und Kreise entdecken und beitreten.",
    route: "/gruppen",
    steps: [
      "Entdecken Sie offene Gruppen zum direkten Beitreten oder stellen Sie eine Beitrittsanfrage.",
      "Auf der Gruppenseite finden Sie Mitglieder, Gruppentermine, Gruppen-Wikis und den direkten Link zum Gruppenchat.",
    ],
  },
  {
    key: "gemeindeleben-chat-wiki-mithelfen",
    title: "Chat, Wiki & Mithelfen",
    summary: "Echtzeit-Austausch in Kanälen, Wissen im Wiki teilen und Mithelfen-Listen koordinieren.",
    route: "/chat",
    steps: [
      "Im Bereich „Gemeindeleben“ finden Sie unter „Chat“ Themenkanäle (# allgemein, Konzerte, Mitfahrgelegenheiten), Gruppenchats und 1:1-Direktnachrichten.",
      "Im „Wiki“ sammeln wir Leitfäden und Gruppenseiten; unter „Mithelfen“ tragen Sie sich mit einem Klick in Buffet- oder Helferlisten ein.",
    ],
  },
  {
    key: "tickets",
    title: "Aufgaben & Tickets",
    summary: "Reparaturen im Pfarrhaus, Ideen und Aufgaben gemeinsam im Blick behalten.",
    route: "/tickets",
    steps: [
      "Erstellen Sie eine neue Aufgabe, Idee oder Instandhaltungsmeldung – bei Bedarf auch vertraulich.",
      "Verfolgen Sie Checklisten, Kommentare und Fälligkeiten in der Listen- oder Board-Ansicht.",
    ],
  },
  {
    key: "kirchenvorstand",
    title: "Kirchenvorstand (Sitzungen & Protokolle)",
    summary: "Tagesordnungen, Protokollentwürfe, Aufgabenübernahme und abgenommene Beschlüsse.",
    route: "/kirchenvorstand",
    roleRequired: "kv",
    steps: [
      "Übernehmen Sie bei anstehenden Sitzungen mit einem Klick das Protokoll oder die Andacht.",
      "Erfassen Sie vorläufige Protokolle in Markdown mit Historie und schließen Sie abgenommene Protokolle mit Beschlussnummer ab.",
    ],
  },
  {
    key: "verwaltung",
    title: "Verwaltung & Freischaltungen",
    summary: "Neue Registrierungen prüfen, Einladungslinks versenden und Benutzerrollen verwalten.",
    route: "/verwaltung",
    roleRequired: "approver",
    steps: [
      "Unter „Registrierungen“ prüfen Sie neue Anfragen inklusive Interessensfeldern und schalten Konten frei.",
      "Admins verwalten zudem Rollen, Einladungslinks und den JSON-Datenexport.",
    ],
  },
];

export function getOnboardingTopicsForUser(user: CurrentUserContext): OnboardingTopic[] {
  return ONBOARDING_TOPICS.filter((t) => {
    if (!t.roleRequired) return true;
    if (t.roleRequired === "worship") return user.canPlanWorship;
    if (t.roleRequired === "kv") return user.canAccessKirchenvorstand;
    if (t.roleRequired === "approver") return user.canApproveRegistrations;
    if (t.roleRequired === "admin") return user.isAdmin;
    return true;
  });
}
