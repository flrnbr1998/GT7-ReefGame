# 3 Notifications im Spielstil

## Ursache
`IHUDService.ShowNotification` schrieb in ein einziges Legacy-uGUI-`Text` (Arial, `HUDController.animalReturnLabel`); jede neue Meldung überschrieb die laufende Coroutine, kein Theme, kein TMP. `ShowSavedHint` klonte dasselbe Label.

## Änderungen
- Core (neu): `NotificationKind` (Info/Quest/Unlock/Animal/Habitat), `NotificationLine` (Titel/Detail per `\n`, `TitleIsHeadline`), `NotificationTiming` (Fade, Min/Max-Dauer, Sekunden je Zeichen, Saved-Dauer), `NotificationPresenter` (pure C#), `Interfaces/INotificationView`.
- `IHUDService`: additiv `ShowNotification(string, NotificationKind)`; `ShowNotification(string)` bleibt (= Info).
- `InventoryTheme`: nur neue Felder `notification*` (Timing, Breite, Abstand, Padding, Schriftgrößen, Hintergrund/Rahmen/Text, Akzentfarbe je Kind) + `NotificationAccent(kind)` + `NotificationTop` (unter Kompass + Zonen-Banner-Platz, keine Überlappung). Keine Revision.
- Gameplay (neu): `NotificationToast` (passive View, baut sich in `Awake`: Panel-Verlauf + Messingrahmen 9-Slice, Akzent-Raute, Titel Heading / Detail Body, einzeilige lange Meldung als Body, `ThemeText.Apply` + `Shadow`, CanvasGroup-Fade + Hereingleiten; plus „Gespeichert“ als Caption unten rechts).
- `HUDController` (kleine Edits): Feld `notificationToast`, erzeugt `NotificationPresenter`, tickt ihn in `Update` (unscaled), delegiert `ShowNotification`/`ShowSavedHint`; Legacy-Label nur Fallback ohne Toast.
- Aufrufer mit Art: HUDController (Tier zurück = Animal, Koralle freigeschaltet = Unlock, jetzt zweizeilig „Neue Koralle freigeschaltet\nName“), `QuestCourierDispatcher` (Animal/Quest, Dank-Zeile zweizeilig Tier\nZeile), `HabitatAnnouncer` (Habitat), `CoralEcologyDirector` Erntehinweis (Habitat). Übrige bleiben Info. Quest-/Dialog-Klassen sonst nicht angefasst.
- Editor: `Assets/Editor/NotificationSetup.cs`, Menü `Riff → Setup Notifications` (idempotent, ersetzt Toast am HUD-Canvas, als letztes Geschwister, weist `HUDController.notificationToast` zu).
- Tests: `Assets/Tests/EditMode/NotificationPresenterTests.cs` (16: Split, Dauer, Queue-Reihenfolge, Deckel 3 (ältestes fällt), Duplikate, gleiche Meldung verlängert, Verkürzung bei Wartenden, Pause/Fortsetzen bei Block, Saved-Hint, Kind-Akzentfarben).

## Entscheidung Sichtbarkeit
Dialog und Tauschmenü halten die Meldung an (unsichtbar, Zeit läuft nicht), danach wird sie von vorn gezeigt; nichts geht verloren (anders als der Zonen-Banner, der verfällt). Bei offenem Inventar bleibt der Toast sichtbar (mittig, liegt rechts neben dem 35-%-Dock, Draw-Order über dem Inventar), weil Meldungen Neuigkeiten tragen.

## Prüfung
- Offline-Compile (Roslyn aus Unity 2021.3.11): gesamtes Core fehlerfrei; Gameplay ohne Fehler in meinen Dateien (nur vorbestehende Fremdfehler: `Unity.VisualScripting.Antlr3` in TreeGrowth/RedComponentGrowth/StaghornCoralGrowth wegen fehlender Referenz im Ad-hoc-Build). `NotificationSetup.cs` nicht separat kompiliert.
- Tests unter Unity-Mono ausgeführt: 15/16 grün; `Theme_AccentColourDiffersPerKind` braucht `ScriptableObject` (nur im Unity-Test-Runner).

## Im Editor
1. `Riff → Setup Notifications` (Riff.unity offen), Szene speichern. Reihenfolge: nach Setup Inventory Panel / Setup Zone UI / Setup Compass Bar (sonst fehlen Theme-Sprites bzw. Positionen; bei fehlenden Sprites Farbfallback).

## Offen
- Play-Test: Lesbarkeit/Höhe der Karte unter dem Banner, Textumbruch bei langen Sätzen, Look von Rahmen (`pixelsPerUnitMultiplier` 2) auf der kleinen Karte.
- Kein eigener „Quest abgeschlossen“-Aufruf gefunden (Story-Quests zeigen es über Welt-Label/Dialog); bei Bedarf ein `ShowNotification(..., Quest)` in `HUDController.HandleQuestCompleted` ergänzen.
