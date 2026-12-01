<div align="center">

# 🏭 TIA-mcp

**Siemens TIA Portal als Werkzeug für KI-Assistenten (Claude, Copilot …)**

MCP-Server auf Basis von TIA Portal Openness: Projekt lesen, Bausteine in SCL/KOP/FUP schreiben, übersetzen,
exportieren und importieren, direkt aus dem Chat.

![TIA Portal](https://img.shields.io/badge/TIA_Portal-V20-009999?logo=siemens&logoColor=white)
![.NET Framework](https://img.shields.io/badge/.NET_Framework-4.8-512BD4?logo=dotnet&logoColor=white)
![MCP](https://img.shields.io/badge/MCP-stdio-black)
![Platform](https://img.shields.io/badge/Windows-only-0078D6?logo=windows&logoColor=white)
![License](https://img.shields.io/badge/Lizenz-MIT-green)

</div>

---

## Inhalt

- [Was ist das?](#was-ist-das)
- [Was kann er?](#was-kann-er)
- [Installation auf einem neuen System](#installation-auf-einem-neuen-system)
- [Benutzung](#benutzung)
- [Konfiguration](#konfiguration)
- [Fehlerbehebung](#fehlerbehebung)
- [Entwicklung](#entwicklung)
- [Herkunft und Lizenz](#herkunft-und-lizenz)

---

## Was ist das?

Ein [Model Context Protocol](https://modelcontextprotocol.io)-Server (stdio), der sich über **TIA Portal Openness**
an ein laufendes TIA Portal hängt. Ein KI-Assistent bekommt damit rund **120 Werkzeuge**, um das gerade geöffnete
Projekt zu lesen und zu bearbeiten.

```
┌──────────────┐   MCP (stdio)   ┌──────────────────┐   Openness   ┌──────────────────┐
│ Claude Code  │ ◄─────────────► │ TiaMcpServer.exe │ ◄──────────► │ TIA Portal V20   │
│ Claude App   │                 │  (.NET 4.8, x64) │              │ (offenes Projekt)│
│ VS Code      │                 └────────┬─────────┘              └──────────────────┘
└──────────────┘                          │ Export / Import
                                          ▼
                                 Export-Ordner (XML, SCL, AWL, DB, UDT)
```

Dieser Stand ist ein Fork von [heilingbrunner/tiaportal-mcp](https://github.com/heilingbrunner/tiaportal-mcp) (v0.4.0),
**für TIA Portal V20 neu gebaut** und um viele Korrekturen erweitert (die ausgelieferte Extension läuft nur mit V21).
Was geändert wurde, steht in [CHANGELOG-V20.md](CHANGELOG-V20.md).

<p align="center">
  <img src="docs/images/fup-beispiel.jpg" width="820" alt="Per MCP erzeugte FUP-Netzwerke in TIA Portal V20">
  <br><sub>OB1 „Main“ in FUP, komplett vom Assistenten als SimaticML erzeugt und über <code>WriteBlockSource</code> importiert.</sub>
</p>

---

## Was kann er?

| Bereich | Beispiele | Wichtige Tools |
| --- | --- | --- |
| 🔌 **Verbinden** | an laufendes TIA hängen, Instanz wählen, Umgebung prüfen | `TiaConnect`, `GetPortals`, `GetState`, `Doctor` |
| 🌳 **Projekt erkunden** | Projektbaum, Geräte, PLC-Übersicht | `GetProjectTree`, `GetSoftwareTree`, `GetDevices`, `GetPlcSummary` |
| 🧱 **Bausteine lesen** | Liste, Schnittstelle (DB/FB/FC/OB), Quelltext, SimaticML | `GetBlocks`, `GetBlockInterface`, `GetSourceBlock`, `GetXmlBlock` |
| ✍️ **Bausteine schreiben** | SCL/AWL/DB/UDT als Quelle, **KOP/FUP als XML**, mit Übersetzen und Compiler-Meldungen | `WriteBlockSource`, `CreateFB`, `CreateInstanceDB` |
| 🗂️ **Bausteine verwalten** | kopieren, verschieben, umbenennen, löschen, Gruppen | `CopyBlock`, `MoveBlock`, `RenameBlock`, `DeleteBlock`, `CreateBlockGroup` |
| 🏷️ **Variablen** | Variablentabellen, Tags mit Kommentar, Konstanten | `GetTags`, `CreateTag`, `UpdateTag`, `CreateUserConstant` |
| 👀 **Beobachten** | Beobachtungs- und Forcetabellen | `GetWatchTables`, `CreateWatchTable`, `ImportWatchTable` |
| 📐 **Datentypen** | UDTs lesen, kopieren, verschieben | `GetTypes`, `GetTypeInfo`, `CopyType`, `MoveType` |
| 🔍 **Suchen** | Volltext in SCL/KOP/FUP (mit Netzwerk), Verwendungsstellen, Querverweise | `FindInCode`, `WhereUsed`, `GetCrossReferences` |
| ⚙️ **Übersetzen** | ganze PLC oder einzelner Baustein, Report als Tabelle | `CompilePlcSoftware`, `CompileCodeBlock` |
| 📦 **Export/Import** | Programm, Bausteine, Tags, Hardware (AML), OPC UA | `ExportPlcProgram`, `TiaPull*`, `TiaPush*`, `PreviewImport` |
| 💾 **Projekt** | speichern (nur auf Wunsch), speichern unter, schließen | `SaveProject`, `SaveAsProject`, `CloseProject` |

**Sicherheitsnetz**

- **Nur lesen**, solange der Server nicht mit `--allow-write` startet. Ohne den Schalter sind die verändernden
  Tools gar nicht registriert.
- Jede Änderung läuft in einer **TIA-Transaktion** und wird bei einem Fehler komplett zurückgerollt. Importe mehrerer
  Dateien (`TiaPush`, `ImportPlcProgramChanges`, `OverwritePlcProgram`) haben **eine Transaktion pro Datei**: Eine
  fehlerhafte Datei wird allein zurückgerollt und mit der Meldung von TIA in `Failures` genannt, die anderen bleiben.
- Änderungen liegen nur **im Speicher**, bis jemand `SaveProject` aufruft.
- **Keine Rückfragen:** Schreib- und Import-Tools laufen ohne Bestätigungsdialog. Wer einen Dialog („Yes, import“)
  vor jedem Import will, startet den Server mit `--confirm-writes`.
- **Argumente werden geprüft:** Ein unbekannter oder fehlender Parametername wird mit der Parameterliste des Tools
  gemeldet („did you mean 'regexName'?“), das Tool läuft dann nicht. Ohne diese Prüfung ignoriert das MCP-SDK falsch
  geschriebene Namen und meldet sonstige Fehler nur als „An error occurred invoking …“.
- TIA selbst fragt bei jedem neuen Server-Programm nach dem **Openness-Zugriff**.

**Freigaben im Client:** Fragt der Agent trotzdem bei jedem Tool-Aufruf nach, kommt die Frage vom Client, nicht vom
Server. So wird der Server dort dauerhaft freigegeben:

| Client | Einstellung |
| --- | --- |
| Claude Code | `/permissions` → Allow `mcp__vscode-tiaportal-mcp` (oder in `settings.json` unter `permissions.allow`) |
| GitHub Copilot CLI | Start mit `--allow-tool 'vscode-tiaportal-mcp'` (alle Tools dieses Servers) |
| VS Code (Copilot Chat) | im Bestätigungsdialog des Tools „Immer erlauben“ wählen |

Die vollständige englische Tool-Referenz des Upstream-Projekts liegt in [docs/REFERENCE.md](docs/REFERENCE.md), die
Arbeitsanleitung für Agenten (Abläufe, FUP-Rezept, Stolperfallen) in [docs/ANLEITUNG.md](docs/ANLEITUNG.md).

---

## Installation auf einem neuen System

### 1. Voraussetzungen

| | Was | Prüfen |
| --- | --- | --- |
| ✅ | Windows 10/11 x64 | |
| ✅ | **TIA Portal V20** mit Openness (wird bei der TIA-Installation mit installiert) | `C:\Program Files\Siemens\Automation\Portal V20\PublicAPI\V20\Siemens.Engineering.dll` existiert |
| ✅ | Benutzer in der lokalen Gruppe **„Siemens TIA Openness“** | `whoami /groups \| findstr Openness` |
| ✅ | .NET Framework 4.8 (Laufzeit) | bei Windows 10/11 vorhanden |
| ✅ | **.NET SDK** 8 oder neuer (nur zum Bauen) | `dotnet --version` |
| ✅ | Git | `git --version` |
| ➕ | ein MCP-Client: Claude Code, Claude Desktop oder VS Code | |

> **Gruppe „Siemens TIA Openness“:** Ein Administrator fügt den Benutzer hinzu (*Computerverwaltung → Lokale
> Benutzer und Gruppen → Gruppen*), danach **ab- und wieder anmelden**. Der Server ändert die Gruppe nicht selbst.

### 2. Variante A: Release-Paket herunterladen (ohne Bauen, empfohlen)

Kein .NET SDK und kein Git nötig.

1. Unter [**Releases**](https://github.com/schwarzemax-debug/TIA-mcp/releases/latest) die Datei
   `TIA-mcp-v<Version>-tia20.zip` herunterladen und entpacken.
2. Im entpackten Ordner:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Install.ps1 -RegisterClaudeCode
   ```

Das kopiert den Server nach `%USERPROFILE%\TiaMcp\server`, entsperrt die heruntergeladenen Dateien, legt
`%USERPROFILE%\TiaMcp\Project\tia.json` an, prüft mit `--doctor` und meldet den Server in Claude Code an
(Optionen wie unten: `-InstallDir`, `-SoftwarePath`, `-ReadOnly`). Die `LIESMICH.md` im Paket listet jede Datei
und wozu sie gebraucht wird.

### 3. Variante B: aus dem Quellcode bauen

```powershell
git clone https://github.com/schwarzemax-debug/TIA-mcp.git
cd TIA-mcp
.\tools\Install-TiaMcp.ps1 -RegisterClaudeCode
```

Das Skript

1. prüft TIA-Openness-DLL, .NET SDK und die Openness-Gruppe,
2. baut den Server nach `%USERPROFILE%\TiaMcp\server`,
3. legt den Export-Ordner `%USERPROFILE%\TiaMcp\Project` mit einer `tia.json` an,
4. startet `TiaMcpServer.exe --doctor` als Selbsttest,
5. meldet den Server mit `-RegisterClaudeCode` in Claude Code an (Scope *user*, Name `vscode-tiaportal-mcp`),
6. gibt den JSON-Eintrag für andere Clients aus.

| Parameter | Standard | Bedeutung |
| --- | --- | --- |
| `-TiaVersion` | `20` | TIA-Hauptversion (Build und `--tia-major-version`) |
| `-InstallDir` | `%USERPROFILE%\TiaMcp` | Zielordner für `server\` und `Project\` |
| `-SoftwarePath` | `PLC_1` | Name der PLC im Projekt (Preset für alle Tools) |
| `-ReadOnly` | aus | ohne `--allow-write` installieren |
| `-RegisterClaudeCode` | aus | `claude mcp add` ausführen |

> Bei einem Update muss Claude geschlossen sein (oder `Kill-TiaMcpServers.bat` laufen), sonst ist die EXE gesperrt.

### 4. Variante C: von Hand bauen

```powershell
dotnet build src\TiaMcpServer\TiaMcpServer.csproj -c Release -o "$env:USERPROFILE\TiaMcp\server"
mkdir "$env:USERPROFILE\TiaMcp\Project"; copy samples\tia.json "$env:USERPROFILE\TiaMcp\Project\"
& "$env:USERPROFILE\TiaMcp\server\TiaMcpServer.exe" --tia-major-version 20 --doctor
```

Andere TIA-Version: `-p:TiaVersion=19` an `dotnet build` anhängen (getestet ist nur V20, für V21 die
[Upstream-Extension](https://github.com/heilingbrunner/tiaportal-mcp) verwenden).

### 5. Im MCP-Client eintragen

<details open>
<summary><b>Claude Code</b></summary>

```powershell
claude mcp add -s user vscode-tiaportal-mcp -- "$env:USERPROFILE\TiaMcp\server\TiaMcpServer.exe" `
  --tia-major-version 20 --software-path PLC_1 --export-path "$env:USERPROFILE\TiaMcp\Project" `
  --keep-structure --allow-write
```

Alternativ als Projekt-Config: [samples/claude-code/.mcp.json](samples/claude-code/.mcp.json). Danach in Claude Code
mit `/mcp` prüfen, ob `vscode-tiaportal-mcp` verbunden ist.

</details>

<details>
<summary><b>Claude Desktop</b></summary>

`%APPDATA%\Claude\claude_desktop_config.json` (bzw. *Einstellungen → Entwickler → Konfiguration bearbeiten*):

```json
{
  "mcpServers": {
    "vscode-tiaportal-mcp": {
      "command": "C:\\Users\\<NAME>\\TiaMcp\\server\\TiaMcpServer.exe",
      "args": [
        "--tia-major-version", "20",
        "--software-path", "PLC_1",
        "--export-path", "C:\\Users\\<NAME>\\TiaMcp\\Project",
        "--keep-structure",
        "--allow-write"
      ]
    }
  }
}
```

Claude Desktop danach komplett beenden und neu starten.

</details>

<details>
<summary><b>VS Code / GitHub Copilot</b></summary>

Siehe [samples/vscode/mcp.json](samples/vscode/mcp.json) (`.vscode/mcp.json` im Arbeitsordner oder Benutzer-Config).

</details>

<details>
<summary><b>PAGER (ACP-Client)</b></summary>

*Einstellungen → KI-Agent → MCP-Server → „＋ MCP-Server“*:

| Name | Befehl | Argumente |
| --- | --- | --- |
| `vscode-tiaportal-mcp` | `C:\Users\<NAME>\TiaMcp\server\TiaMcpServer.exe` | `--tia-major-version 20 --software-path PLC_1 --export-root C:\Users\<NAME>\TiaMcp --keep-structure --allow-write` |

PAGER startet pro Sitzung einen eigenen Server. Den Ordner nennt PAGER dem Agenten im Prompt (z. B.
„Exportordner: Projekte\Anlage1“); der Agent übergibt ihn mit `TiaConnect` als `exportFolder`.

</details>

### 6. Agent-Anleitung hinterlegen (optional, empfohlen)

Damit der Assistent die Eigenheiten kennt (Ablauf, FUP-Rezept, „nie selbst speichern“), in der globalen
`%USERPROFILE%\.claude\CLAUDE.md` z. B. eintragen:

```markdown
# TIA Portal (MCP-Server `vscode-tiaportal-mcp`)
Bevor du TIA-Portal-Tools benutzt, lies <Pfad zum Repo>\docs\ANLEITUNG.md.
Nie selbst `SaveProject` aufrufen, nur auf ausdrücklichen Wunsch.
```

---

## Benutzung

1. **TIA Portal V20 starten und das Projekt öffnen.** Der Server arbeitet immer mit dem gerade offenen Projekt.
2. Im Chat einfach loslegen, z. B. *„Verbinde dich mit TIA“*. Der Assistent ruft `TiaConnect` auf.
3. **Beim ersten Zugriff fragt TIA „Openness-Zugriff erlauben?“.** Der Dialog liegt oft *hinter* dem TIA-Fenster.
   Mit „Ja“ bestätigen; danach läuft der Aufruf weiter (bei Zeitüberschreitung einfach wiederholen).
4. Arbeiten, prüfen, und erst wenn alles passt: *„Speichere das Projekt“*.

### Beispiel-Prompts

```text
Zeig mir die Bausteinstruktur von PLC_1.
Welche Bausteine verwenden "M_Freigabe" und in welchem Netzwerk?
Erklär mir FB_Motor und zeig die Schnittstelle.
Schreib einen SCL-FB "FB_Ventil" mit Auf/Zu-Rückmeldung, Laufzeitüberwachung und Störausgang.
Erzeuge eine Variablentabelle "IO_Station2" mit diesen Eingängen: …
Baue OB1 in FUP: Netzwerk 1 Freigabe aus Not-Halt UND Motorschutz, Netzwerk 2 Aufruf FB_Motor …
Übersetze die PLC-Software und zeig mir alle Fehler.
Kopiere FC_Skalierung als FC_Skalierung_Druck.
Exportiere alle Bausteine in den Export-Ordner.
```

### Kurzbefehle („Porcelain“)

| Im Chat | Wirkung |
| --- | --- |
| `tia connect` | an TIA hängen, PLC-Pfade ermitteln |
| `tia pull` / `tia pull blocks FB_.*` | Programm bzw. Auswahl in den Export-Ordner schreiben |
| `tia pull tagtables`, `tia pull hardware` | Variablentabellen bzw. Hardware (AML) exportieren |
| `tia push preview` / `tia push` | geänderte Dateien zurück ins Projekt (braucht Git im PATH) |

---

## Konfiguration

| Argument | Bedeutung |
| --- | --- |
| `--tia-major-version <n>` | TIA-Hauptversion, hier **`20`** (Standard wäre 21) |
| `--software-path <pfad>` | feste PLC für alle Tools, z. B. `PLC_1` (bei mehreren PLCs weglassen) |
| `--export-path <ordner>` | Basisordner für Export und Import (enthält `tia.json`) |
| `--export-root <ordner>` | statt eines festen Ordners: der Agent wählt den Export-/Importordner pro Sitzung (`TiaConnect` mit `exportFolder`), nur unterhalb dieses Ordners |
| `--keep-structure` | Gruppenstruktur des Projekts im Export-Ordner nachbilden |
| `--allow-write` | verändernde Tools freischalten (ohne: nur lesen) |
| `--confirm-writes` | vor jedem Import und vor dem ersten `WriteBlockSource` einen Bestätigungsdialog zeigen (Standard: aus) |
| `--trust-writes` | veraltet, ohne Wirkung (Schreiben braucht standardmäßig keine Bestätigung mehr) |
| `--project-path <datei>` | Rückfall-Projekt, falls in TIA keines offen ist |
| `--with-dependencies` | `GetSourceBlock`/`GetSourceType` liefern Abhängigkeiten mit |
| `--logging <1\|2\|3>` | 1 = stderr, 2 = Debug-Ausgabe, 3 = Windows-Ereignisanzeige |
| `--doctor` | Umgebungsbericht ausgeben und beenden |

Gesetzte Presets (`--software-path`, `--export-path`, …) sind **bindend**: Das Modell kann sie nicht überschreiben
und schreibt so nie in fremde Ordner. `GetState` zeigt die aktiven Werte.

**Ordner pro Sitzung (`--export-root`):** Für Clients, die pro Agent-Sitzung einen eigenen Server starten und dem
Agenten den Ablageort mitteilen (z. B. PAGER). Der Agent ruft `TiaConnect` mit `exportFolder` auf (relativ zum Root
oder absolut, nie außerhalb). Danach gilt der Ordner für alle Export- und Import-Tools so bindend wie
`--export-path`; ein neuer Ordner wird mit `tia.json` und `git init` vorbereitet. Ein weiterer `TiaConnect` mit
anderem `exportFolder` wechselt den Ordner. Details: [docs/REFERENCE.md](docs/REFERENCE.md).

**`tia.json`** im Export-Ordner legt die Dateiformate fest (z. B. SCL als `.scl`, KOP/FUP als `.xml`); Vorlage in
[samples/tia.json](samples/tia.json), anlegen auch per `tia init`.

---

## Fehlerbehebung

| Symptom | Ursache / Lösung |
| --- | --- |
| `TiaConnect` hängt | Openness-Dialog wartet in TIA, oft **hinter** dem Hauptfenster → „Ja“ klicken |
| MCP „Connection closed“ beim Start | `--doctor` ausführen. Häufig: Benutzer nicht in „Siemens TIA Openness“, oder *Smart App Control* blockiert die unsignierte EXE (Ereignisanzeige → CodeIntegrity, ID 3077) |
| `User is not in the required group …` | Benutzer zur Gruppe hinzufügen, **ab- und anmelden** |
| Build: `Siemens.Engineering` nicht gefunden | TIA-Version/Pfad passt nicht → `-p:TiaVersion=…` bzw. `-p:TiaPortalDir=…` |
| `Block not found` | voller Pfad nötig (`Gruppe/Untergruppe/Name`); `GetBlocks` zeigt ihn |
| Export schlägt fehl | Baustein inkonsistent → erst `CompilePlcSoftware` |
| `The connection with the name 'en' is not connected` | offener Pin im FUP-XML; `WriteBlockSource` ergänzt `<OpenCon>` meist selbst |
| `ImportPlcProgramChanges`/`tia push` scheitert | braucht Git im PATH; alternativ `WriteBlockSource` oder `OverwritePlcProgram` |
| Update: Datei gesperrt | laufender Server hält die EXE → Claude schließen oder `Kill-TiaMcpServers.bat` |

Mehr in [docs/ANLEITUNG.md](docs/ANLEITUNG.md#6-typische-fehler).

---

## Entwicklung

```
TIA-mcp/
├─ src/TiaMcpServer/          Server (C#, .NET Framework 4.8, x64)
│  ├─ ModelContextProtocol/   MCP-Tools, Prompts, Antworttypen
│  └─ Siemens/                Openness-Zugriff (Portal.*.cs)
├─ tests/TiaMcpServer.Test/   MSTest (Unit- und TIA-Integrationstests)
├─ tools/                     Installation, Release-Paket, Test-Clients, FUP-Generator
├─ packaging/                 Install.ps1 und LIESMICH.md für das Release-ZIP
├─ samples/                   Client-Konfigurationen, tia.json
└─ docs/                      Anleitung, Referenz, Bilder
```

```powershell
dotnet build -c Release

# Unit-Tests ohne TIA-Verbindung (die Integrationstests ausgenommen)
$skip = 'Test1Portal','Test2ProjectSession','Test21Project','Test3Devices','Test4Software','Test5McpServer'
dotnet test --filter (($skip | ForEach-Object { "FullyQualifiedName!~$_" }) -join '&')
```

Die ausgenommenen Integrationstests öffnen und schließen Projekte in einer laufenden TIA-Instanz und erwarten
Testprojekte auf dem Rechner. Nur bewusst ausführen.

**Ohne Claude testen:** `tools/mcp-session.ps1` startet den Server einmal (ein TIA-Dialog), `tools/mcp-call.ps1`
schickt beliebig viele Tool-Aufrufe hinein:

```powershell
Start-Job { & "$using:PWD\tools\mcp-session.ps1" -ConfigPath "$using:PWD\samples\claude-code\.mcp.json" -QueueDir C:\Temp\mcpq }
.\tools\mcp-call.ps1 -QueueDir C:\Temp\mcpq -Tool TiaConnect      # in TIA „Ja“ klicken
.\tools\mcp-call.ps1 -QueueDir C:\Temp\mcpq -Tool GetSoftwareTree
.\tools\mcp-call.ps1 -QueueDir C:\Temp\mcpq -Stop
```

---

## Herkunft und Lizenz

- Basis: [heilingbrunner/tiaportal-mcp](https://github.com/heilingbrunner/tiaportal-mcp) von J. Heilingbrunner, MIT-Lizenz
  ([LICENSE.txt](LICENSE.txt)). Upstream-Historie: [CHANGELOG.md](CHANGELOG.md).
- V20-Anpassungen dieses Forks: [CHANGELOG-V20.md](CHANGELOG-V20.md).
- *Siemens*, *TIA Portal* und *SIMATIC* sind Marken der Siemens AG. Dieses Projekt ist nicht mit Siemens verbunden.
  `Siemens.Engineering.dll` ist **nicht** enthalten; sie kommt aus der lokalen TIA-Installation.

> ⚠️ Der Server verändert echte Automatisierungsprojekte. Änderungen vor dem Speichern prüfen und nie ungetestet
> auf eine Anlage laden.
