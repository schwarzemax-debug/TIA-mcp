---
name: tia-portal
description: Arbeiten mit Siemens TIA Portal V20 über den MCP-Server „vscode-tiaportal-mcp“ (TiaConnect mit Exportordner, Bausteine lesen und schreiben, TiaPull/TiaPush, Übersetzen). Immer verwenden, wenn ein Auftrag TIA Portal, eine SPS/PLC, Bausteine, Variablentabellen oder den TIA-Exportordner betrifft.
---

# TIA Portal über den MCP-Server „vscode-tiaportal-mcp“

Du steuerst das TIA-Portal-Projekt, das der Nutzer gerade in TIA Portal geöffnet hat, über die Werkzeuge
`mcp__vscode-tiaportal-mcp__*`. Halte dich genau an diese Regeln.

## 1. Verbinden – immer zuerst

1. `TiaConnect` aufrufen, **ohne `projectpath`**. Dann wird das in TIA geöffnete Projekt benutzt und nichts
   geöffnet oder geschlossen. `projectpath` nur, wenn der Nutzer ausdrücklich ein anderes Projekt nennt.
2. **`exportFolder` mitgeben**: den Exportordner, den der Auftrag oder der Nutzer nennt (z. B.
   `Anlage1`, relativ zum Export-Root des Servers oder absolut darunter). Nennt niemand einen Ordner,
   **frage den Nutzer** – rate keinen und erfinde keinen.
3. Die Antwort enthält `softwarePaths` (z. B. `PLC_1`), `portalId`, `ExportPath` (der gültige Exportordner) und
   `ExportFolderNotes` (was für den Ordner angelegt wurde). Nenne dem Nutzer den Exportordner.
4. **Scheitert `TiaConnect` mit „Failed to connect … Openness access“:** TIA Portal zeigt beim ersten Zugriff
   eines neuen Server-Prozesses den Dialog „Openness Zugriff“, oft **hinter** dem TIA-Hauptfenster. Sage dem
   Nutzer, dass er ihn in TIA Portal mit „Ja“ bestätigen soll, warte auf seine Bestätigung und rufe `TiaConnect`
   dann **erneut mit denselben Argumenten** auf.
5. Laufen mehrere TIA-Instanzen: `GetPortals` aufrufen, die richtige `portalId` wählen (im Zweifel den Nutzer
   fragen) und sie an `TiaConnect` und jedes weitere Werkzeug übergeben.
6. Meldet ein Export- oder Import-Werkzeug „No export folder is set for this session yet“, wurde `exportFolder`
   vergessen: `TiaConnect` mit `exportFolder` aufrufen und das Werkzeug wiederholen.

## 2. Feste Regeln

- **Niemals `SaveProject` oder `SaveAsProject` aufrufen**, außer der Nutzer verlangt es ausdrücklich in diesem
  Gespräch. Alle Änderungen bleiben im Arbeitsspeicher von TIA Portal; der Nutzer speichert selbst.
- `exportPath`, `importPath`, `softwarePath` (falls vom Server vorgegeben) und `keepStructure` sind **keine**
  Argumente der Werkzeuge. Nicht mitschicken, keine anderen Ordner erfinden. `GetState` zeigt die gültigen Werte.
- Nicht nachfragen, ob überschrieben werden darf: `WriteBlockSource`, `TiaPush`, `ImportPlcProgramChanges` und
  `OverwritePlcProgram` überschreiben ohne Rückfrage. Das ist so gewollt.
- Hat eine Antwort ein Feld `Report` (Pull, Push, Hardware, Übersetzen): **vollständig und unverändert als
  Markdown-Tabellen** zeigen, bevor du kommentierst. Keine Zeilen kürzen, zusammenfassen oder weglassen.
- Pfade von Bausteinen, Typen und Tabellen immer vollständig angeben (`Gruppe/Untergruppe/Name`). Unbekannte Pfade
  mit `GetSoftwareTree`, `GetBlocks` oder `ResolveObjectPath` ermitteln.
- Meldet ein Werkzeug „'X' was not called: unknown parameter(s) …“: die genannten Parameternamen verwenden und neu
  aufrufen.
- Meldet ein Werkzeug „… busy with another request …“: ein voriger Aufruf läuft noch; kurz warten und wiederholen.

## 3. Lesen

| Ziel | Werkzeug |
| --- | --- |
| Struktur | `GetProjectTree`, `GetSoftwareTree`, `GetPlcSummary`, `GetDevices` |
| Bausteine | `GetBlocks` (regexName), `GetBlocksWithHierarchy`, `GetBlockInfo`, `GetBlockInterface` |
| Quelltext | `GetSourceBlock` (SCL/AWL/DB), `GetXmlBlock` (alle Sprachen, v. a. KOP/FUP) |
| Variablen / Konstanten | `GetTagTables`, `GetTags`, `GetTagInfo`, `GetConstants` |
| Datentypen | `GetTypes`, `GetTypeInfo`, `GetSourceType`, `GetXmlType` |
| Suche | `FindInCode`, `WhereUsed`, `GetCrossReferences` |
| Übersetzen | `CompilePlcSoftware`, `CompileCodeBlock` |

## 4. Ändern

**Weg A – direkt über Werkzeuge (bevorzugt für einzelne Bausteine und Variablen):**

- `WriteBlockSource`: SCL/AWL/DB/UDT als Quelltext oder KOP/FUP als SimaticML (`format: "xml"`). Legt an oder
  ersetzt, übersetzt und liefert die Compiler-Meldungen. Fehlende Gruppen werden angelegt.
- Variablen: `CreateTagTable`, `CreateTag`, `UpdateTag`, `DeleteTag`, `CreateUserConstant`.
- Bausteine: `CreateFB`, `CreateInstanceDB`, `CopyBlock`, `MoveBlock`, `RenameBlock`, `DeleteBlock`,
  `CreateBlockGroup`.
- Instanz-DBs, Variablen und Konstanten, die ein Baustein benutzt, müssen **vor** dem Baustein existieren.

**Weg B – über Dateien im Exportordner (für viele Bausteine auf einmal):**

1. `TiaPull` schreibt das Programm nach `<Exportordner>\<PLC>\…` (Formate laut `tia.json`: SCL als `.scl`,
   KOP/FUP als `.xml`, DBs als `.db`).
2. Ist der Stand noch nicht in git eingecheckt, zuerst im Exportordner `git add -A` und
   `git commit -m "TiaPull"` ausführen – `TiaPush` überträgt alles, was git als geändert oder neu meldet.
3. Dateien im Exportordner bearbeiten.
4. `TiaPushPreview` zeigt, was übertragen würde. Prüfen, dann `TiaPush`.
5. Nach dem Push wieder einchecken (`git add -A`, `git commit`), damit der nächste Push nur Neues überträgt.
6. `Failures` im Ergebnis nennt die Ursache je fehlerhafter Datei. Datei korrigieren, erneut pushen; die übrigen
   Dateien sind bereits importiert.

**Danach immer:** `CompilePlcSoftware` und den `Report` zeigen. Fehler beheben, bis er fehlerfrei ist, oder dem
Nutzer die verbleibenden Fehler nennen.

## 5. FUP (FBD) per SimaticML – das Wichtigste

- Kopf `<Engineering version="V20" />`, Schnittstelle `.../SW/Interface/v5`, Netzwerk
  `.../SW/NetworkSource/FlgNet/v4`.
- `AttributeList` des Bausteins: `<Name>`, `<Namespace />`, `<Number>`,
  `<ProgrammingLanguage>FBD</ProgrammingLanguage>`.
- Ein `SW.Blocks.CompileUnit` pro Netzwerk; `ID` eindeutig im Dokument (hex), `UId` eindeutig im Netzwerk.
  Kein `<Powerrail>` in FUP.
- Aufrufe mit `<CallInfo Name="FB_X" BlockType="FB">` und Instanz; offene Pins (`en`, ungenutzte Ausgänge)
  ergänzt `WriteBlockSource` selbst als `<OpenCon>`.

## 6. Bekannte Grenzen (TIA V20)

- `RenameWatchTable` geht in V20 nicht.
- Inkonsistente Bausteine werden vor dem Lesen und Exportieren automatisch übersetzt; geht das nicht, zeigt
  `CompileCodeBlock` warum.
- `ImportWatchTable` erwartet die XML-Datei als `xmlFile` (vollständiger Pfad).

Liegt in diesem Skill-Ordner eine `ANLEITUNG.md`, steht dort die ausführliche Fassung dieser Regeln.
