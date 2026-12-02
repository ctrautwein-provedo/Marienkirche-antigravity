# GemeindeApp – Webapp für die Organisation der Kirchgemeinde

Eine moderne, barrierearme Blazor-Webanwendung (.NET 10, C#, SQLite, ASP.NET Core Identity), die Gemeindemitgliedern hilft, Gruppen, Gottesdienste, Termine, gemeinsame Buffets/Wikis und Absprachen einfach zu organisieren – vorkonfiguriert mit Beispieldaten der **Ev.-Luth. Marienkirchgemeinde Leipzig-Stötteritz** (`marienkirche-leipzig.de`).

## Enthaltene Module

- **Mein Gemeindeleben (Dashboard):** Nächster Gottesdienst, offene Dienste zur 1-Klick-Übernahme, eigene Termine, Gruppen und aktive Mitbringlisten.
- **Gruppen & Kreise:** Offene und geschlossene Gruppen sowie Musikensembles (*Kantoreichor*, *Posaunenchor Stötteritz*, *Kurrende*, *Gemeindeband „#Hashtag“*, *Blockflötenquartett*, *Nachhaltigkeitsausschuss*, *Junge Gemeinde*, *Kalles Freunde*, *Einfallspinsel*, *Vergiss mein nicht*, *Gebetskreis & Morgenlob*, *Seniorentreff & Bibelabend*, *Kochgruppe & Spieleabend*), mehrere Gruppenleiter, Beitrittsanfragen, Einzel- & Serientermine, Zu-/Absagen (RSVP).
- **Gottesdienste:** Übersicht mit Abendmahl, Taufe, Familiengottesdienst, Kirchenkaffee, Kollekte und Dienste-Besetzung (*Pfarrperson, Kirchner, Lektor, Musik, Technik, Kirchenkaffee*). Admins und `GottesdienstPlaner` planen Dienste; Gemeindemitglieder können sich auf offene Dienste selbst eintragen.
- **Terminkalender:** Monatsansicht + mobile Terminliste, Filterung nach Gottesdiensten/Gruppen sowie `.ics`-Kalenderexport (`/api/kalender/export.ics`).
- **Wiki & Mitbringlisten (Buffet-Modus):** Kollaboratives Markdown-Wiki mit Änderungshistorie sowie interaktiven Live-Mitbring-/Helferlisten.
- **Echtzeit-Chat:** Öffentliche Themenkanäle (`# allgemein`, `# stötteritzer-konzerte`, `# mitfahrgelegenheiten`), automatische Gruppen-Chats und 1:1-Direktnachrichten.
- **Benutzerverwaltung & Auth:**
  - Registrierung mit E-Mail-Bestätigung (**Double-Opt-In**), lokal protokolliert im Admin-Postausgang (`/admin/mails`), sofern kein SMTP-Server konfiguriert ist.
  - Einladungslinks durch Admins oder Gruppenleiter (`/konto/einladung/{token}`).
  - Rollenmodell: `Benutzer`, `GottesdienstPlaner`, `Admin` (+ gruppenbezogene `Gruppenleiter`-Rechte).
  - Vorbereitete OAuth-Anmeldung für **Google**, **Microsoft** und **Facebook**.

## Starten

```bash
cd src/GemeindeApp.Web
dotnet run
```

Die lokale SQLite-Datenbank wird beim ersten Start automatisch unter `src/GemeindeApp.Web/App_Data/gemeinde.db` angelegt und mit Beispieldaten der Marienkirchgemeinde Leipzig-Stötteritz befüllt.

## Demo-Zugänge (Passwort für alle: `Gemeinde2026!`)

- **Admin & GD-Planer (Pfarramt Stötteritz):** `admin@kirchgemeinde.local`
- **Gottesdienst-Planerin (Pfarrerin Friederike Kaltofen):** `pfarramt@kirchgemeinde.local`
- **Gottesdienst-Planer (Pfarrer Paul Glüer):** `glueer@kirchgemeinde.local`
- **Kirchenmusik (Kantor Reimar Apel – Kantoreichor & Kurrende):** `musik@kirchgemeinde.local`
- **Leitung Posaunenchor (Frieder Flesch):** `posaunen@kirchgemeinde.local`
- **Leitung Blockflötenquartett (Christiane Oertel):** `floeten@kirchgemeinde.local`
- **Gemeindemitglied & Gruppenleiter (Lukas Becker):** `mitglied@kirchgemeinde.local`

## OAuth (Google, Microsoft, Facebook) & SMTP konfigurieren

Hinterlegen Sie die Zugangsdaten über `dotnet user-secrets` oder in `src/GemeindeApp.Web/appsettings.json`:

```json
"Authentication": {
  "Google": { "ClientId": "...", "ClientSecret": "..." },
  "Microsoft": { "ClientId": "...", "ClientSecret": "..." },
  "Facebook": { "AppId": "...", "AppSecret": "..." }
},
"Smtp": {
  "Host": "smtp.example.org",
  "Port": "587",
  "EnableSsl": "true",
  "Username": "...",
  "Password": "...",
  "FromEmail": "gemeinde@example.org",
  "FromName": "Kirchgemeinde St. Marien"
}
```

## Tests ausführen

```bash
dotnet test
```

## Testweise Veröffentlichung (Fly.io)

Die Dateien `Dockerfile`, `.dockerignore` und `fly.toml` (Region `fra` / Frankfurt, persistentes Volume für `/app/App_Data`) liegen bereit. Eine Schritt-für-Schritt-Anleitung für PowerShell finden Sie in [DEPLOY_FLY.md](DEPLOY_FLY.md).
