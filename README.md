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
- [Einsatz in PAGER](#einsatz-in-pager)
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

PAGER braucht eine eigene Einrichtung (Exportordner pro Sitzung mit `--export-root`, Skill, Workflow). Die
vollständige Anleitung steht im Abschnitt [Einsatz in PAGER](#einsatz-in-pager).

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

## Einsatz in PAGER

[PAGER](https://github.com/ynkblw/PAGER) fragt in Workflows Schritt für Schritt Angaben ab und schickt daraus einen
Auftrag an einen KI-Agenten. Dieser Abschnitt beschreibt, wie der TIA-Server in PAGER eingetragen wird und wie der
Agent damit im TIA-Projekt arbeitet. Er bezieht sich auf PAGER 0.4 mit Claude Code als Agent.

### So hängt alles zusammen

```text
PAGER ──ACP──▶ claude-agent-acp ──▶ Claude Code ──MCP (stdio)──▶ TiaMcpServer.exe ──Openness──▶ TIA Portal V20
  │                                                                     │
  └─ Lauf-Ordner %LOCALAPPDATA%\PAGER\runs\…                            └─ Exportordner <Export-Root>\<exportFolder>
```

- Jeder **Lauf** eines Workflows in PAGER ist **eine** Agent-Sitzung. PAGER startet dafür Claude Code und gibt ihm
  die eingetragenen MCP-Server mit. Claude Code startet daraufhin **einen eigenen `TiaMcpServer.exe`-Prozess**, der
  bis zum Ende des Laufs lebt. Alle Agent-Fenster eines Laufs und der abschließende Auftrag teilen sich diesen
  Prozess.
- Der Server arbeitet immer mit dem Projekt, das **in diesem Moment in TIA Portal geöffnet** ist. Er öffnet,
  schließt und **speichert nichts von selbst**.
- Den **Export-/Importordner** wählt der Agent zu Beginn jeder Sitzung selbst: Er ruft `TiaConnect` mit dem
  Argument `exportFolder` auf. Erlaubt sind nur Ordner unterhalb des **Export-Roots**, den ihr beim Eintragen des
  Servers mit `--export-root` festlegt. Ein fester `--export-path` wie bei Claude Code wäre für PAGER ungeeignet,
  weil dann alle Läufe in denselben Ordner schreiben.

### 1. Voraussetzungen

| | Was | Prüfen / Hinweis |
| --- | --- | --- |
| ✅ | **TIA Portal V20** mit Openness | `C:\Program Files\Siemens\Automation\Portal V20\PublicAPI\V20\Siemens.Engineering.dll` existiert |
| ✅ | Windows-Benutzer in der Gruppe **„Siemens TIA Openness“** | `whoami /groups \| findstr Openness`, siehe [Voraussetzungen](#1-voraussetzungen) |
| ✅ | **TIA-mcp ab v0.4.3** (erst ab dieser Version gibt es `--export-root` und `exportFolder`) | `TiaMcpServer.exe --tia-major-version 20 --doctor` zeigt `Server: TiaMcpServer 0.4.3.0` oder neuer |
| ✅ | **PAGER** (Windows: `PAGER\PAGER.exe` aus dem [PAGER-Release](https://github.com/ynkblw/PAGER/releases/latest)) | startet, *Einstellungen* lässt sich öffnen |
| ✅ | **Node.js** | `node --version` |
| ✅ | **Claude Code**, angemeldet | `claude --version`, Anmeldung mit `claude auth login` |
| ✅ | **ACP-Adapter** für Claude Code | `npm install -g @agentclientprotocol/claude-agent-acp` (ohne ihn startet PAGER ihn bei jedem Lauf über `npx`, das dauert länger) |
| ✅ | **Git** im `PATH` mit Name und E-Mail | `git --version`; `git config --global user.name "…"` und `git config --global user.email "…"` – ohne Identität scheitert jeder `git commit` des Agenten |

### 2. TIA-Server installieren

Release-Paket `TIA-mcp-v<Version>-tia20.zip` (ab 0.4.3) von den
[Releases](https://github.com/schwarzemax-debug/TIA-mcp/releases/latest) laden, entpacken und im entpackten Ordner
ausführen:

```powershell
powershell -ExecutionPolicy Bypass -File .\Install.ps1
```

- Ohne `-RegisterClaudeCode`, wenn ihr den Server **nur in PAGER** benutzt. Nutzt ihr ihn **auch direkt in Claude
  Code**, lest vorher [Claude Code und PAGER auf demselben Rechner](#13-claude-code-und-pager-auf-demselben-rechner).
- Ergebnis: `%USERPROFILE%\TiaMcp\server\TiaMcpServer.exe`. Das Skript prüft am Ende mit `--doctor`, ob TIA
  Openness gefunden wird und der Benutzer in der Openness-Gruppe ist. Steht dort ein Fehler, erst beheben.
- Von Hand prüfen:

  ```powershell
  & "$env:USERPROFILE\TiaMcp\server\TiaMcpServer.exe" --tia-major-version 20 --doctor
  ```

### 3. Export-Root festlegen

Der Export-Root ist der Ordner, **unter dem** der Agent die Exportordner anlegen darf. Empfehlung:

```text
C:\Users\<NAME>\TiaMcp\
├── server\                 TiaMcpServer.exe (nicht unter dem Export-Root)
├── Project\                fester Exportordner für Claude Code (--export-path), nicht für PAGER
└── Projekte\               ◀ Export-Root für PAGER (--export-root)
    ├── Anlage1\            ◀ exportFolder "Anlage1" (vom Agenten angelegt)
    │   ├── .git\           git-Repository, mit dem TiaPush Änderungen erkennt
    │   ├── tia.json        Exportformate (SCL als .scl, KOP/FUP als .xml …)
    │   └── PLC_1\          Programm nach TiaPull (Programmbausteine\, PLC-Datentypen\ …)
    └── Linie2\Station3\    ◀ exportFolder "Linie2\Station3"
```

- Nehmt einen **eigenen** Ordner (hier `Projekte`), nicht `TiaMcp` selbst: Sonst dürfte der Agent auch in
  `server\` oder in den Claude-Code-Ordner `Project\` exportieren.
- Der Export-Root muss nicht existieren, der Server legt die Ordner bei Bedarf an.
- **Ein Exportordner pro TIA-Projekt, über alle Läufe hinweg derselbe.** Dort liegt die git-Historie: `TiaPush`
  überträgt alles, was git seit dem letzten Commit als geändert oder neu meldet. Ein neuer Ordner pro Lauf hätte keine
  Historie, und ein Push würde jedes Mal das ganze Programm neu importieren.
- Netzlaufwerke funktionieren, sind aber langsamer (git und viele kleine Dateien). Lokal ist besser.

### 4. PAGER mit Claude Code verbinden

In PAGER **Einstellungen → Verbindung zur KI**:

1. **Übergabe:** `KI-Agent über ACP (Claude Code · GitHub Copilot CLI)`.
2. Darunter erscheint **KI-Agent einrichten**. **Agent:** `Claude Code`.
3. Im Kasten **Einrichtung prüfen** auf **↻ Erneut prüfen** klicken. Jede Zeile muss ✅ zeigen (Claude Code CLI,
   Version, ACP-Adapter, Anmeldung). Fehlt etwas, öffnen **Installieren …**, **Anmelden …** bzw. **Node.js laden ↗**
   ein Terminal mit dem passenden Befehl bzw. die Download-Seite.
4. **Claude Code CLI:** leer lassen (PAGER sucht `claude` im `PATH`) und den Haken *„Diese Claude Code CLI für den
   Adapter verwenden (empfohlen)“* gesetzt lassen.
5. **ACP-Adapter:** leer lassen.
6. **🔌 Verbindung testen (ACP)** klicken. PAGER startet den Agenten, öffnet eine Sitzung und schließt sie wieder,
   ohne Nachricht an die KI. Erwartet: Agent, Version, Modi und Modelle werden angezeigt.
7. Unten auf **Speichern** klicken.

Der **Einrichtungsassistent** (*Einstellungen → PAGER einrichten → Einrichtung starten*) bietet die Wahl
„Claude Code“ nur im **Entwicklermodus** an und richtet sonst die GitHub Copilot CLI ein. Für diese Anleitung also
entweder die Schritte oben von Hand gehen oder vorher *Einstellungen → Entwicklermodus* einschalten. Der Assistent
ändert die Liste der MCP-Server nicht.

### 5. TIA-Server in PAGER eintragen

Im selben Bereich (**KI-Agent einrichten**) steht unten die Tabelle **MCP-Server**:

1. **＋ MCP-Server** klicken. Es erscheint eine leere Zeile.
2. Die drei Zellen per Doppelklick ausfüllen:

   | Spalte | Eintrag |
   | --- | --- |
   | **Name** | `vscode-tiaportal-mcp` |
   | **Befehl** | `C:\Users\<NAME>\TiaMcp\server\TiaMcpServer.exe` |
   | **Argumente** | `--tia-major-version 20 --software-path PLC_1 --export-root C:\Users\<NAME>\TiaMcp\Projekte --keep-structure --allow-write` |

3. Unten auf **Speichern** klicken. Die Einträge gelten ab dem **nächsten** Lauf; ein laufender Lauf behält seinen
   Server.

`<NAME>` ist euer Windows-Benutzername (`echo $env:USERNAME`). Tragt vollständige Pfade ein; Platzhalter wie
`%USERPROFILE%` werden in diesen Feldern nicht zuverlässig ersetzt.

**Regeln für die Felder:**

- **Name genau so schreiben:** `vscode-tiaportal-mcp`. Claude Code nennt die Werkzeuge danach
  (`mcp__vscode-tiaportal-mcp__TiaConnect` …), und der Skill und der Beispiel-Workflow unten beziehen sich darauf.
- Argumente werden an Leerzeichen getrennt. Pfade **mit Leerzeichen** in doppelte Anführungszeichen setzen, z. B.
  `--export-root "D:\TIA Export\Projekte"`. Backslashes bleiben unter Windows erhalten.
- Eine Zeile ohne **Befehl** ignoriert PAGER. Unpaarige Anführungszeichen meldet PAGER beim Speichern als
  „MCP-Server „…“: Argumente ungültig“.
- Umgebungsvariablen (`env`) lassen sich in der Tabelle nicht eintragen. Der TIA-Server braucht keine.

**Die Argumente im Einzelnen:**

| Argument | Pflicht | Bedeutung |
| --- | --- | --- |
| `--tia-major-version 20` | ja | TIA-Hauptversion. Ohne die Angabe nimmt der Server 21 und findet V20 nicht. |
| `--export-root <ordner>` | ja | Export-Root aus Schritt 3. Erst damit bietet `TiaConnect` das Argument `exportFolder` an. |
| `--software-path PLC_1` | nein | Feste PLC für alle Werkzeuge. **Weglassen, wenn eure Projekte mehrere PLCs haben** oder die PLC nicht `PLC_1` heißt; dann gibt der Agent `softwarePath` selbst an (aus der Antwort von `TiaConnect`). |
| `--keep-structure` | nein | Gruppen des Projekts (Bausteinordner) im Exportordner als Unterordner nachbilden. Empfohlen. |
| `--allow-write` | nein | Schaltet die Werkzeuge frei, die das Projekt ändern (Bausteine schreiben, Variablen anlegen, `TiaPush` …). **Weglassen für reines Lesen**: Dann sieht der Agent diese Werkzeuge gar nicht. |
| `--export-path <ordner>` | nein | Zusätzlich zu `--export-root` angegeben: Ordner, der gilt, bis der Agent einen `exportFolder` wählt. In PAGER normalerweise weglassen, damit jeder Lauf den Ordner bewusst wählt. |
| `--confirm-writes` | nein | Fragt vor jedem Import über einen Dialog des Clients nach. In PAGER nicht geprüft, daher nicht empfohlen. |
| `--project-path <datei>` | nein | Projekt, das geöffnet wird, wenn in TIA keines offen ist. In PAGER besser weglassen und das Projekt selbst in TIA öffnen. |

**Alternativ in der Einstellungsdatei:** PAGER speichert die Tabelle in `%APPDATA%\PAGER\settings.json` unter
`mcp_servers`. Nur bei **geschlossenem** PAGER bearbeiten, Backslashes in JSON verdoppeln:

```json
"mcp_servers": [
  {
    "name": "vscode-tiaportal-mcp",
    "command": "C:\\Users\\<NAME>\\TiaMcp\\server\\TiaMcpServer.exe",
    "args": [
      "--tia-major-version", "20",
      "--software-path", "PLC_1",
      "--export-root", "C:\\Users\\<NAME>\\TiaMcp\\Projekte",
      "--keep-structure",
      "--allow-write"
    ]
  }
]
```

### 6. Weitere Einstellungen unter „KI-Agent einrichten“

| Feld | Empfehlung | Warum |
| --- | --- | --- |
| **Freigaben** (nur im Entwicklermodus sichtbar) | `Alles erlauben (Standard)` | Die TIA-Werkzeuge laufen ohne Rückfrage. Bei `Jedes Mal nachfragen` muss jeder TIA-Aufruf in PAGER bestätigt werden, auch reine Lesezugriffe. `Lesen automatisch erlauben` gibt nur Werkzeuge frei, die der Agent als Lesen meldet; MCP-Werkzeuge zählen nicht sicher dazu, rechnet also auch dort mit Rückfragen. `Alle Werkzeuge ablehnen` macht den TIA-Server unbrauchbar. |
| **Zeitlimit** | `60 min` (Standard 30, höchstens 240) | Gilt für den abschließenden Auftrag eines Laufs. TIA ist langsam: Der erste `TiaConnect` wartet bis zu 10 Minuten auf den Openness-Dialog, ein Pull, Push oder Übersetzen eines großen Programms dauert Minuten. |
| **Modell** | leer oder nach Wunsch | Lässt sich im Agent-Fenster auch während des Laufs wechseln. |
| **Parameter** | leer | Für den TIA-Server nicht nötig. |

### 7. Skill einrichten (empfohlen)

Der Agent kennt die Regeln des TIA-Servers nicht von selbst: `exportFolder` wählen, nie selbst speichern,
Openness-Dialog, Reports vollständig zeigen, Ablauf von Pull und Push. Dafür liegt ein fertiger Skill im Repository:
[samples/pager/skills/tia-portal/SKILL.md](samples/pager/skills/tia-portal/SKILL.md). PAGER kopiert Skills vor jedem
Lauf nach `<Lauf-Ordner>\.claude\skills\`, wo Claude Code sie als Projekt-Skills findet.

1. Skill-Ordner anlegen und die Dateien laden (PowerShell):

   ```powershell
   $skills = "$env:USERPROFILE\PAGER-Skills"
   New-Item -ItemType Directory -Force "$skills\tia-portal" | Out-Null
   $base = "https://raw.githubusercontent.com/schwarzemax-debug/TIA-mcp/main"
   Invoke-WebRequest -UseBasicParsing "$base/samples/pager/skills/tia-portal/SKILL.md" -OutFile "$skills\tia-portal\SKILL.md"
   # optional: die ausführliche Agenten-Anleitung, auf die der Skill verweist
   Invoke-WebRequest -UseBasicParsing "$base/docs/ANLEITUNG.md" -OutFile "$skills\tia-portal\ANLEITUNG.md"
   ```

   Ergebnis: `%USERPROFILE%\PAGER-Skills\tia-portal\SKILL.md` (und `ANLEITUNG.md`).
2. In PAGER **Einstellungen → Skills → Skill-Ordner**: den **übergeordneten** Ordner
   `C:\Users\<NAME>\PAGER-Skills` wählen, nicht `tia-portal` selbst. PAGER liest ihn sofort ein.
3. In der Liste erscheint **tia-portal** mit seiner Beschreibung. Wenn nicht: **↻ Neu einlesen**; ein Hinweis unter
   der Liste nennt den Grund (z. B. Ordner nicht gefunden).
4. Unten auf **Speichern** klicken.

Eigene Regeln (z. B. Namenskonventionen eurer Bausteine) könnt ihr direkt in die `SKILL.md` schreiben; sie gelten ab
dem nächsten Lauf.

### 8. Beispiel-Workflow importieren

[samples/pager/workflows/tia-auftrag.yaml](samples/pager/workflows/tia-auftrag.yaml) ist ein fertiger Workflow
„**TIA Portal – Auftrag**“:

```powershell
Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/schwarzemax-debug/TIA-mcp/main/samples/pager/workflows/tia-auftrag.yaml" -OutFile "$env:USERPROFILE\Downloads\tia-auftrag.yaml"
```

In PAGER **Einstellungen → Workflows → Importieren …** und die Datei wählen. Auf der Startseite erscheint die
Kachel 🏭 **TIA Portal – Auftrag** in der Kategorie *Automatisierung*.

Der Workflow hat drei Schritte:

| Schritt | Inhalt |
| --- | --- |
| **Projekt und Exportordner** | **Exportordner** (Pflicht, relativ zum Export-Root, z. B. `Anlage1` → `…\TiaMcp\Projekte\Anlage1`), **PLC-Software** (nur bei mehreren PLCs) |
| **Auftrag** | **Was soll der Agent tun?** – *Nur lesen und erklären*, *Programm in den Exportordner holen (TiaPull)* oder *Programm ändern*; **Beschreibung des Auftrags**; bei *Programm ändern* zusätzlich **Wie soll der Agent ändern?** – *Direkt über die Werkzeuge* oder *Über Dateien im Exportordner* |
| **Arbeit im TIA-Projekt** | Agent-Fenster. Die Startnachricht wird automatisch gesendet: `TiaConnect` mit eurem Exportordner, die festen Regeln und euer Auftrag. Ihr seht jeden Werkzeugaufruf und könnt nachsteuern (`Strg+Enter` sendet). **Weiter** geht es, sobald der Agent geantwortet hat. |

Danach folgt die Seite **Überprüfen & starten**. **▶ An Claude Code senden** schickt einen letzten Auftrag in dieselbe
Sitzung: ein Protokoll in Markdown (Auftrag, Verbindung, Schritte, geänderte Objekte, Übersetzungsergebnis, offene
Punkte). Es erscheint als Ergebnis und im
**Verlauf** (`tia-protokoll.md`). Den Workflow könnt ihr mit **Bearbeiten** im Editor anpassen. PAGER legt dabei eine
eigene Kopie an.

### 9. Ein Lauf Schritt für Schritt

1. **TIA Portal V20 starten und das Projekt öffnen.** Läuft TIA mehrfach, arbeitet der Agent mit der Instanz, die
   ihr ihm nennt (siehe Schritt 6 dieser Liste).
2. In PAGER die Kachel **TIA Portal – Auftrag** öffnen, Exportordner und Auftrag eingeben, **Weiter**.
3. Im Agent-Fenster ruft der Agent `TiaConnect` mit `exportFolder` auf. Ist der Exportordner neu, legt der Server ihn
   an, schreibt `tia.json` hinein und führt `git init` aus; einen vorhandenen Ordner lässt er, wie er ist. Was er
   angelegt hat, steht in der Antwort unter `ExportFolderNotes`.
4. **Openness-Dialog:** Für jeden neuen Server-Prozess, also **bei jedem Lauf**, fragt TIA Portal im Dialog
   „Openness Zugriff“, ob das Programm zugreifen darf. Der Dialog liegt oft **hinter dem TIA-Hauptfenster**
   (in der Taskleiste nachsehen).
   - **„Ja“** erlaubt den Zugriff für diesen Prozess. Der nächste Lauf fragt wieder.
   - **„Ja, alle“** speichert die Freigabe für dieses Programm dauerhaft in TIA Portal. Ob ihr das wollt,
     entscheidet ihr bzw. eure IT.
   - Bis zur Bestätigung wartet `TiaConnect` (höchstens etwa 10 Minuten) und meldet dann „Failed to connect …
     Openness access“. Bestätigt den Dialog und schreibt dem Agenten „bestätigt“; er ruft `TiaConnect` erneut auf.
     Der Exportordner gilt schon ab dem ersten Versuch.
5. Der Agent arbeitet den Auftrag ab und zeigt die **Reports** der Werkzeuge (Pull, Push, Übersetzen) als Tabellen.
6. Laufen mehrere TIA-Instanzen, ruft der Agent `GetPortals` auf und fragt nach der richtigen Instanz (Prozess-ID).
7. **Weiter** führt zur Seite **Überprüfen & starten**; **▶ An Claude Code senden** erzeugt das Protokoll. Danach
   endet die Sitzung und mit ihr der Server-Prozess.
8. **Änderungen speichern:** Der Agent speichert nie. Prüft die Änderungen in TIA Portal und speichert dort selbst
   (*Projekt → Speichern*). Ohne Speichern gehen sie beim Schließen von TIA verloren.

### 10. Den Agenten in eigenen Workflows und im Agent-Fenster ansteuern

**Eigene Workflows:** Startnachricht eines Agent-Fensters bzw. Prompt-Vorlage brauchen mindestens diese Angaben (die
Frage `exportordner` ist ein Textfeld im Workflow):

```jinja
Arbeite mit Siemens TIA Portal über den MCP-Server „vscode-tiaportal-mcp“ (Skill „tia-portal“).
1. Rufe `TiaConnect` ohne `projectpath` auf, mit `exportFolder` = `{{ answers.exportordner }}`.
   Scheitert die Verbindung mit „Openness access“, bitte mich, den Dialog in TIA Portal zu bestätigen,
   und rufe `TiaConnect` danach erneut auf.
2. Rufe niemals `SaveProject` auf.
3. Zeige jedes `Report`-Feld vollständig als Markdown-Tabellen.

Auftrag: {{ answers.beschreibung }}
```

- `{{ answers.<id> }}` setzt den Rohwert ein; für Pfade ist das richtig. `{{ anzeige.<id> }}` formatiert für Menschen.
- Agent-Fenster und abschließender Auftrag teilen sich **eine** Sitzung: `TiaConnect` reicht einmal am Anfang. Soll
  der abschließende Auftrag nur zusammenfassen, schreibt hinein: „Benutze dafür keine Werkzeuge.“
- **Rückgabe** (*Allgemein* im Editor): `Antwort als Text` verwenden. Die Dateien des TIA-Servers liegen im
  Exportordner, nicht im Ordner `ergebnisse\` des Laufs. PAGER zeigt sie deshalb nicht als Ergebnis-Dateien an; das
  Protokoll nennt den Pfad.

**Im Agent-Fenster frei schreiben** – Beispiele:

| Nachricht | Was der Agent tut |
| --- | --- |
| `tia connect Anlage1` | `TiaConnect` mit `exportFolder` = `Anlage1` |
| `Wechsle in den Exportordner Linie2\Station3` | erneut `TiaConnect` mit dem neuen `exportFolder` |
| `tia pull` / `tia pull blocks FB_.*` | Programm bzw. Auswahl in den Exportordner schreiben |
| `tia push preview` / `tia push` | geänderte Dateien zeigen bzw. ins Projekt übertragen |
| `Erklär mir FB_Saege und zeig, wo DB_Saege benutzt wird.` | `GetSourceBlock`, `WhereUsed` … |
| `Schreib einen SCL-FB "FB_Ventil" mit Auf/Zu-Rückmeldung und übersetze.` | `WriteBlockSource`, `CompilePlcSoftware` |
| `Zeig mir den Serverstatus.` | `GetState` (Export-Root, aktueller Exportordner, Schreibmodus) |

### 11. Wo liegt was?

| Was | Ort |
| --- | --- |
| PAGER-Einstellungen (inkl. MCP-Server) | `%APPDATA%\PAGER\settings.json` |
| Eigene und importierte Workflows | `%APPDATA%\PAGER\workflows\*.yaml` |
| Lauf-Ordner (Arbeitsordner des Agenten) | `%LOCALAPPDATA%\PAGER\runs\<Datum>_<Uhrzeit>_tia-auftrag\` mit `AUFTRAG.md`, `agent_tia.md` (Verlauf des Agent-Fensters), `tia-protokoll.md`, `meta.json`, `.claude\skills\tia-portal\` |
| Exportordner des TIA-Servers | `<Export-Root>\<exportFolder>\` mit `.git\`, `tia.json`, `<PLC>\…` |
| TIA-Projekt und Änderungen | im Arbeitsspeicher von TIA Portal, bis ihr dort speichert |

### 12. Prüfen, ob alles richtig eingerichtet ist

Im Agent-Fenster (z. B. im Workflow oder im mitgelieferten Workflow „Agent-Direktkontakt (Test)“) schreiben:
*„Rufe `GetState` vom TIA-Server auf und zeig mir das Ergebnis.“* Erwartet:

| Feld | Erwarteter Wert |
| --- | --- |
| `exportRoot` | euer Export-Root, z. B. `C:\Users\<NAME>\TiaMcp\Projekte` |
| `presets` | `softwarePath` (falls gesetzt), `keepStructure`; nach `TiaConnect` mit `exportFolder` auch `exportPath` und `importPath` = gewählter Exportordner |
| `allowWrite` | `true` mit `--allow-write`, sonst `false` |

Fehlt `exportRoot`, läuft nicht der Server aus PAGER, sondern ein anders eingetragener,
oder `--export-root` fehlt in den Argumenten. Siehe [Abschnitt 13](#13-claude-code-und-pager-auf-demselben-rechner).

### 13. Claude Code und PAGER auf demselben Rechner

`Install.ps1 -RegisterClaudeCode` meldet den Server in Claude Code **benutzerweit** an (Scope *user*, Name
`vscode-tiaportal-mcp`, mit `--export-path`). PAGER startet ebenfalls Claude Code. Ob Claude Code in PAGER-Läufen
zusätzlich diese benutzerweite Anmeldung lädt und welche der beiden gleichnamigen Definitionen dann gilt, legt der
Adapter fest. Darauf solltet ihr euch nicht verlassen:

1. Mit `GetState` prüfen (Abschnitt 12). Zeigt es `exportRoot`, ist alles in Ordnung.
2. Wenn nicht: die benutzerweite Anmeldung entfernen und den Server für Claude Code **pro Projektordner** eintragen.
   PAGER-Läufe arbeiten in ihrem eigenen Lauf-Ordner und sehen diese Datei nicht:

   ```powershell
   claude mcp remove -s user vscode-tiaportal-mcp
   cd C:\Pfad\zu\eurem\Arbeitsordner        # dort, wo ihr Claude Code direkt startet
   claude mcp add -s project vscode-tiaportal-mcp -- "$env:USERPROFILE\TiaMcp\server\TiaMcpServer.exe" `
     --tia-major-version 20 --software-path PLC_1 --export-path "$env:USERPROFILE\TiaMcp\Project" `
     --keep-structure --allow-write
   ```

   Das legt `.mcp.json` in diesem Ordner an; Claude Code fragt beim ersten Start dort, ob es den Server benutzen darf.
3. Nicht gleichzeitig aus Claude Code und PAGER im **selben** TIA-Projekt schreiben. Beide Server-Prozesse greifen
   auf dieselbe TIA-Instanz zu; ein Aufruf wartet, solange der andere läuft, und Änderungen überschneiden sich.

**Server aktualisieren:** Laufende Server-Prozesse sperren die EXE. Vor dem Update alle PAGER-Läufe beenden (bzw.
PAGER schließen) und Claude Code schließen oder `Kill-TiaMcpServers.bat` aus dem Release-Paket ausführen, dann
`Install.ps1` erneut starten. Die PAGER-Einträge bleiben gültig, solange der Pfad gleich bleibt. Nach einem Update
fragt TIA beim nächsten Lauf wieder nach dem Openness-Zugriff, auch wenn ihr vorher „Ja, alle“ gewählt hattet.

### 14. Fehlerbehebung in PAGER

| Meldung / Verhalten | Ursache | Lösung |
| --- | --- | --- |
| Agent kennt keine TIA-Werkzeuge | Zeile in **MCP-Server** fehlt, **Befehl** leer oder falscher Pfad, nicht gespeichert | Eintrag prüfen, **Speichern**, neuen Lauf starten. Pfad testen: `& "<Befehl>" --tia-major-version 20 --doctor` |
| Server startet nicht, Werkzeuge fehlen nach einem Update | EXE von Windows blockiert (Smart App Control, „Mark of the Web“) | `--doctor` aus PowerShell starten; Release-Dateien mit `Install.ps1` installieren (entsperrt sie). Siehe [Fehlerbehebung](#fehlerbehebung) |
| `'exportFolder' is not available: the server was not started with '--export-root'` | `--export-root` fehlt in den Argumenten oder die Claude-Code-Anmeldung ist aktiv | Argumente prüfen; [Claude Code und PAGER auf demselben Rechner](#13-claude-code-und-pager-auf-demselben-rechner) |
| `No export folder is set for this session yet …` | Agent hat `TiaConnect` ohne `exportFolder` aufgerufen | Ihm schreiben: „Rufe `TiaConnect` mit `exportFolder` = `Anlage1` auf.“ Skill einrichten (Abschnitt 7) |
| `'exportFolder' '…' lies outside '…'` | Ordner liegt nicht unter dem Export-Root (auch `..\…` wird abgewiesen) | Ordner relativ zum Export-Root angeben, z. B. `Anlage1` |
| `TiaConnect` hängt bzw. `Failed to connect to TIA Portal … Openness access` | Openness-Dialog in TIA wartet auf Bestätigung | Dialog „Openness Zugriff“ (oft hinter dem TIA-Fenster) mit „Ja“ bestätigen, dem Agenten „bestätigt“ schreiben |
| `No project is open in TIA-Portal instance …` | In TIA ist kein Projekt geöffnet | Projekt in TIA öffnen, dann `TiaConnect` wiederholen |
| Agent arbeitet in der falschen TIA-Instanz | Mehrere Instanzen laufen | Ihm die Prozess-ID nennen oder `GetPortals` aufrufen lassen |
| `TiaPush` will das ganze Programm importieren | Exportordner ohne Commit nach dem Pull, oder ein neuer Exportordner | Nach `TiaPull` mit git einchecken (`git add -A`, `git commit`); immer denselben Exportordner pro Projekt verwenden |
| `ExportFolderNotes`: `No git repository: …` | git fehlt im `PATH` | git installieren; `TiaPull` funktioniert auch ohne, `TiaPush` nicht |
| `git commit` des Agenten scheitert mit „Please tell me who you are“ | git-Identität fehlt | `git config --global user.name "…"` und `git config --global user.email "…"` |
| Bei jedem TIA-Aufruf erscheint eine Freigabe in PAGER | Freigabe-Regel ist nicht `Alles erlauben` | Entwicklermodus → **Freigaben** → `Alles erlauben (Standard)` |
| Lauf bricht mit Zeitüberschreitung ab | **Zeitlimit** zu knapp | Zeitlimit erhöhen (Abschnitt 6) |
| `… busy with another request …` | ein voriger TIA-Aufruf läuft noch (auch aus einem anderen Client) | warten; nicht parallel aus Claude Code und PAGER arbeiten |
| Werkzeuge zum Schreiben fehlen | Server ohne `--allow-write` | gewollt für reines Lesen; sonst Argument ergänzen |
| `'X' was not called: unknown parameter(s) …` | Agent hat einen falschen Argumentnamen benutzt | Er korrigiert das selbst anhand der Meldung; sonst Skill einrichten |

**Sicherheit:** `--export-root` begrenzt nur den Export-/Importordner des Servers. Das ist keine Sandbox: Die
eigenen Werkzeuge von Claude Code (Dateien, Terminal), Pfade in Einzeldatei-Werkzeugen (`filePath`, `xmlFile`)
und `SaveAsProject` sind nicht darauf beschränkt. Für reines Lesen `--allow-write` weglassen.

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
