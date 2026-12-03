# Arbeits-Prompts (nächste Ausbaustufe)

| # | Datei | Abhängig von | Parallel möglich mit |
|---|---|---|---|
| 01 | `01-schwebeteilchen-god-rays.md` | — | 02 |
| 02 | `02-korallen-freischaltung-story-quests.md` | — | 01 |
| 03 | `03-spielstaende-endlosspiel.md` | 02 | — |
| 04 | `04-hauptmenue-charaktererstellung.md` | 03 (01 empfohlen) | — |
| 05 | `05-muell-auto-loeschen-entfernen.md` | — | — |
| 06 | `06-muell-partikelsystem.md` | 05 (beide fassen Müll-Prefabs an) | — |
| 07 | `07-muell-locator-groesser.md` | 06 | — |
| 08 | `08-spieler-kamera-steuerung.md` | — (nach Commit von 07) | — |
| 09 | `09-karte-pop-out-fenster.md` | — (nach Commit von 01–08; fasst Karte/HUD/Input/Theme/InventoryPanelSetup an) | — |
| 10 | `10-korallen-craften-zersetzung-deko.md` | 08 (Fadenkreuz/Pointer-Ray) | — |

Referenzbilder für 04: `references/`.

## So startest du einen Prompt

Neue Claude-Code-Session in diesem Repo öffnen und schreiben:

> Lies `docs/prompts/02-korallen-freischaltung-story-quests.md` und setze ihn vollständig um.

01 und 02 können gleichzeitig in zwei Sessions laufen (andere Dateien) — dann jeweils mit eigenem Worktree,
damit sie sich nicht in die Quere kommen. 03 und 04 nacheinander, jeweils nach dem Commit des Vorgängers.

Vorher sinnvoll: den aktuellen Working Tree committen (Icon-Fix, Prefab-Änderungen), damit jede Session sauber startet.
