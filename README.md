# GemeindeApp – Marienkirche Portal (Next.js + Supabase + Vercel)

Das interne Gemeindeportal der **Ev.-Luth. Marienkirchgemeinde Leipzig-Stötteritz** – vollständig neu aufgebaut ohne .NET mit **Next.js (App Router)**, **TypeScript**, **Tailwind CSS v4** und **Supabase** für direktes Deployment auf **Vercel + Supabase**.

Die öffentliche Webseite und das CMS wurden entfernt. Das Portal konzentriert sich auf eine aufgeräumte, intuitive interne Organisation mit **Light & Dark Mode** sowie einer **komplett scrollbar-freien Top-Workspace-Navigation**.

## UX & Navigation ("Modern Sanctuary")

- **Keine Navigations-Scrollbalken:** Eine fixierte 64px-Top-Leiste mit **5 Arbeitsbereichen** (`Übersicht`, `Termine & Dienste`, `Gemeinde`, `Austausch`, `Leitung`) ersetzt die alte Seitenleiste. Auf Mobilgeräten gibt es eine feste 5-Tab-Leiste am unteren Rand.
- **Kontextuelle Sub-Navigation:** Mehrseitige Bereiche zeigen direkt unter der Kopfzeile klare Unter-Tabs (z. B. `Gottesdienste & Dienste` | `Terminkalender`).
- **`⌘K` / `Strg+K` Command Palette:** Direkte Schnellsuche über Bereiche, Gruppen, Wikis/Mitbringlisten, Mitglieder und Aktionen.
- **Light & Dark Mode:** Umschaltbar in der Kopfzeile oder unter `Mein Profil & Darstellung` (*Warmes Pergament & Salbeigrün* bzw. *Tiefe Abendruhe & Schiefer-Tanne*).

## Enthaltene Module

- **Übersicht (`/`):** Nächster Gottesdienst, offene Dienste zur 1-Klick-Übernahme, nächste Termine, eigene Aufgaben/Tickets, Gruppen und aktive Mitbringlisten.
- **Gottesdienste & Dienstplan (`/gottesdienste`):** Liturgische Merkmale, Kollekte und Dienstplan mit Selbst-Eintragung sowie Planungsdialog für `Admin` und `GottesdienstPlaner`.
- **Terminkalender (`/kalender`):** Monatsraster & Agenda-Liste, Serientermine (`Weekly`, `BiWeekly`, `MonthlyDate`, `MonthlyNthWeekday`), Zu-/Absagen (RSVP) und `.ics`-Kalenderexport (`/api/kalender/export.ics`).
- **Gruppen & Kreise (`/gruppen`):** 13 vorkonfigurierte Gruppen & Musikensembles, Beitrittsmodi, Leitungsrechte, Gruppentermine, Gruppen-Wikis und Einladungslinks.
- **Mitgliederverzeichnis (`/mitglieder`):** Durchsuchbare Übersicht mit rollen- und datenschutzkonformer Anzeige von Telefonnummern sowie 1-Klick-Direktnachricht.
- **Gemeinde-Chat (`/chat`):** Öffentliche Themenkanäle, Gruppenchats und 1:1-Direktnachrichten (inkl. Antwort-Zitaten und Supabase Realtime).
- **Wiki & Mitbringlisten (`/wiki`):** Sicheres Markdown-Wiki mit Änderungshistorie, Gruppen-/KV-Isolation und interaktiven Buffet-/Helferlisten.
- **Aufgaben & Tickets (`/tickets`):** KPI-Leiste, Listen- und Board-Ansicht, Checklisten, Kommentare, Vertraulichkeit und Standard-Zuständigkeit für Instandhaltung.
- **Kirchenvorstand (`/kirchenvorstand`):** Exklusiv für `Kirchenvorstand` & `Admin` – Sitzungen, Protokollant/Andacht-Übernahme, Entwurfseditor, formale Protokollabnahme und KV-Wiki.
- **Verwaltung (`/verwaltung`):** Registrierungsfreigabe (inkl. Interessensfeldern), Benutzer- & Rollenverwaltung, Einladungslinks und JSON-Export (`/api/admin/export`).

---

## Lokal starten (Demo-Modus ohne Einrichtung)

Sind keine Supabase-Umgebungsvariablen gesetzt, startet die App automatisch im **lokalen Demo-Modus** mit allen Beispieldaten und 1-Klick-Kontowechsel (Passwort: `Gemeinde2026!`):

```bash
npm.cmd install
npm.cmd run dev
```

Öffnen Sie `http://localhost:3000`.

---

## Deployment mit Supabase & Vercel

1. **Supabase-Projekt anlegen** unter [supabase.com](https://supabase.com).
2. Im **Supabase SQL Editor** nacheinander ausführen:
   - `supabase/migrations/0001_initial_schema.sql` (Tabellen, Trigger, RLS-Policies, Storage-Buckets & Realtime)
   - `supabase/seed.sql` (Beispieldaten der Marienkirchgemeinde Leipzig-Stötteritz)
3. **Umgebungsvariablen** (siehe `.env.example`) in **Vercel** hinterlegen:
   - `NEXT_PUBLIC_SUPABASE_URL`
   - `NEXT_PUBLIC_SUPABASE_ANON_KEY`
   - `SUPABASE_SERVICE_ROLE_KEY` (optional für Admin-Einladungs-Flows)
4. Repository mit **Vercel** verbinden und deployen (`npm run build`).

## Tests ausführen

```bash
npm.cmd run test
```
