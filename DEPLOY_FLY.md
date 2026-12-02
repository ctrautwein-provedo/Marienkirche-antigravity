# Testweise Veröffentlichung auf Fly.io (Frankfurt `fra`)

Mit `Dockerfile`, `.dockerignore` und `fly.toml` ist das Projekt direkt für **Fly.io** vorbereitet:
- Serverstandort **Frankfurt (`fra`)**
- Automatisches **HTTPS** inkl. WebSockets für Blazor & Echtzeit-Chat
- Persistentes **1-GB-Volume (`gemeinde_data`)** unter `/app/App_Data` für die SQLite-Datenbank und die Login-Schlüssel (`DataProtection-Keys`)
- Eine einzelne VM-Instanz (wichtig für konsistente SQLite-Zugriffe und Blazor-SignalR-Sitzungen)

---

## 1. Fly.io CLI (`flyctl`) installieren (Windows)

In einer neuen PowerShell:

```powershell
winget install Superfly.flyctl
```

Danach einmal ein **neues** PowerShell-Fenster öffnen, damit `fly` im `PATH` verfügbar ist, und anmelden:

```powershell
fly auth login
```
*(Falls noch kein Konto vorhanden ist: `fly auth signup` – Fly.io fragt beim Anlegen einer App ggf. eine Zahlungsmethode zur Missbrauchsprävention ab; kleine Test-Instanzen bewegen sich im Cent-Bereich bzw. im Rahmen des kostenlosen Guthabens.)*

---

## 2. App erstmals veröffentlichen

Im Projekt-Hauptordner (`C:\Users\ctrau\.gemini\antigravity\scratch\GemeindeApp`):

```powershell
cd C:\Users\ctrau\.gemini\antigravity\scratch\GemeindeApp
fly launch --copy-config --region fra
```

Hinweise bei der Abfrage von `fly launch`:
- Falls der Name `marienkirche-leipzig-test` global bereits vergeben ist, einen eindeutigen Namen wählen (z. B. `marienkirche-stoetteritz-demo`).
- Die Nachfrage zur Übernahme der vorhandenen `fly.toml` mit **Yes** bestätigen.
- Fly.io baut das `Dockerfile` direkt auf den eigenen Build-Servern (lokales Docker Desktop muss dafür nicht gestartet sein), legt das Volume `gemeinde_data` an und stellt die App unter `https://<dein-app-name>.fly.dev` bereit.

---

## 3. Nützliche Befehle für die Präsentation & danach

**Änderungen später erneut ausrollen:**
```powershell
fly deploy
```

**Vor einer Live-Präsentation (keine 1–2 Sek. Aufwachzeit):**
In `fly.toml` vorübergehend `min_machines_running = 1` setzen und `fly deploy` ausführen (oder `fly scale count 1`), danach wieder auf `0` zurückstellen.

**Demo-Hinweis auf der Login-Seite vor echtem Testbetrieb ausblenden:**
```powershell
fly secrets set Parish__ShowDemoLogins=false
```

**Optional OAuth / SMTP für die Test-Instanz hinterlegen:**
```powershell
fly secrets set Authentication__Google__ClientId="..." Authentication__Google__ClientSecret="..."
```
Als Redirect-URI bei Google/Microsoft/Facebook dann eintragen:
- Google: `https://<dein-app-name>.fly.dev/signin-google`
- Microsoft: `https://<dein-app-name>.fly.dev/signin-microsoft`
- Facebook: `https://<dein-app-name>.fly.dev/signin-facebook`

**Logs prüfen:**
```powershell
fly logs
```

**Test-Umgebung nach dem Test wieder vollständig löschen:**
```powershell
fly apps destroy <dein-app-name>
```
