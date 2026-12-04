---
name: delegate
description: Aufgaben in diesem Projekt von Opus planen und von Sonnet-Subagents umsetzen lassen. Opus recherchiert, schreibt je Aufgabe einen so präzisen Prompt, dass Sonnet ihn ohne eigene Design-Entscheidungen umsetzen kann, startet die Agents, prüft ihre Diffs und pflegt danach CLAUDE.md + Memory. Benutzen, wenn der Nutzer mehrere Probleme/Features nennt, „per Subagents“/„delegieren“/„token-sparend“ sagt oder /delegate aufruft.
---

# Opus plant, Sonnet setzt um

Ziel: Sonnet liefert dieselbe Qualität wie Opus, weil Opus vorher alles Denken erledigt, das Urteilsvermögen braucht. Der Prompt ist die Spezifikation — was nicht drinsteht, entscheidet Sonnet selbst, und genau das wollen wir vermeiden.

## 1. Aufteilen
- Eine Aufgabe je unabhängigem Problem/Feature. Für jede Aufgabe notieren, welche Dateien sie voraussichtlich ändert.
- Überschneiden sich zwei Aufgaben in einer Kerndatei (nicht nur additive Edits an geteilten Dateien wie `InventoryTheme.cs`), dann zusammenlegen oder nacheinander statt parallel starten.
- Kleinigkeiten (ein, zwei Edits) macht Opus direkt, kein Agent.

## 2. Recherche durch Opus (vor dem Prompt, knapp halten)
Opus liest gezielt (Grep, kurze Reads), bis es pro Aufgabe sagen kann:
- **Ausgangslage mit Belegen:** relevante Dateien/Klassen mit Datei:Zeile, betroffene Assets, CLAUDE.md-Einträge, die der Agent lesen soll. Was Opus schon geprüft hat, steht als „Bereits belegt“ im Prompt, damit der Agent es nicht erneut sucht.
- **Vermutete Ursachen** (bei Bugs) als nummerierte Prüfliste — nicht als Gewissheit.
- **Alle Design-Entscheidungen**, die Urteilsvermögen brauchen: wo die Regel liegt (welche Klasse/Schicht), Namen neuer Klassen/Felder/Menüs, Datenformat, Save-Version/Migration, Revision/Upgrade bestehender Assets, was im UI wie aussieht, welche Zeichen im Font fehlen. Offene Produktfragen fragt Opus den Nutzer vorher, statt sie dem Agent zu überlassen.
- Opus löst die Aufgabe nicht selbst; Code schreibt der Agent.

## 3. Prompt schreiben
Dateien: `.claude/agent-prompts/<n>_<thema>.md`. Gemeinsame Regeln stehen in `.claude/skills/delegate/agent-rules.md` — jeder Prompt verweist darauf statt sie zu wiederholen.

Aufbau jedes Prompts (deutsch, dicht, keine Prosa-Einleitung):
1. **Titel + Bericht-Pfad**, „Zuerst `.claude/skills/delegate/agent-rules.md` lesen, dann in `CLAUDE.md` die Abschnitte … (Grep)“.
2. **Soll:** beobachtbares Ergebnis aus Sicht des Spielers/Nutzers, mit konkreten Werten (Zahlen, Texte, Tasten, Defaults).
3. **Bereits belegt:** Fakten mit Datei:Zeile / Asset-Pfad.
4. **Vorgehen:** nummerierte Schritte bzw. Prüfliste; bei Bugs „zuerst als fehlschlagenden EditMode-Test reproduzieren“.
5. **Entscheidungen (verbindlich):** Ort der Logik, Namen, Datenformat, Editor-Menü (Name, idempotent, überschreibt nie), Theme-/Config-Felder, Migration.
6. **Nicht:** was ausdrücklich unterbleibt (Scope-Grenzen, Dateien, die tabu sind, verworfene Alternativen).
7. **Tests:** welche Testklasse, welche Fälle mindestens.
8. **Fertig, wenn:** prüfbare Kriterien (Tests grün/offline kompiliert, Menü vorhanden, Bericht mit Editor-Reihenfolge).

Qualitäts-Check vor dem Start (jede Frage mit Ja beantworten können):
- Könnte ein Entwickler ohne Projektkenntnis den Prompt umsetzen, ohne eine Design-Frage zu stellen?
- Sind alle Werte konkret (keine „passend“, „sinnvoll“, „ggf.“ ohne Regel)?
- Ist klar, welche bestehenden Helfer wiederzuverwenden sind (DRY)?
- Sind Dateigrenzen zu parallelen Agents klar?

## 4. Starten
- `Agent` mit `subagent_type: "general-purpose"`, `model: "sonnet"`, `run_in_background: true`, eine Aufgabe je Agent, alle unabhängigen in **einer** Nachricht.
- Prompt an den Agent: „Lies `.claude/agent-prompts/<datei>.md` und arbeite ihn vollständig ab.“ (der Inhalt steht in der Datei, nicht doppelt im Aufruf).
- Will der Nutzer, dass es nach einem Limit-Reset weiterläuft: mit `CronCreate` (einmalig, nach dem Reset-Zeitpunkt) einen Prompt einplanen, der die Schritte 4–6 dieses Skills ausführt; darauf hinweisen, dass der Chat dafür offen bleiben muss.

## 5. Prüfen (Opus, nach jeder Rückmeldung)
- Bericht lesen; `git diff --stat` und die Diffs der Kerndateien stichprobenartig ansehen.
- Gegen den Prompt prüfen: Entscheidungen eingehalten, Regel an einer Stelle, Interfaces in Core/Interfaces, keine Editor-usings in Runtime, Tests decken die genannten Fälle, keine verbotenen Dateien geändert, „Abweichungen“ plausibel.
- Behauptungen nachprüfen, die wichtig sind (z. B. „Test reproduziert den Bug“, „kompiliert“). Kleine Mängel korrigiert Opus selbst; große → Nachauftrag per `SendMessage` an denselben Agent.

## 6. Abschließen
- Workflow-Regeln aus `CLAUDE.md` erfüllen: Einträge `[TODO]` → `[DONE, Code]` bzw. `[FIXED, Code]`, neue Klassen in die Architektur-Übersicht, `memory/architecture_refactor_state.md` und ggf. `memory/vcontainer_bindings.md` aktualisieren. Das macht nur Opus (Agents fassen diese Dateien nicht an).
- Nicht committen, außer der Nutzer verlangt es.
- Zusammenfassung an den Nutzer auf Deutsch, je Aufgabe: Ursache, Fix, Riff-Menüs in Reihenfolge, was nicht geprüft werden konnte, offene Play-Test-Punkte.
