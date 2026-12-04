# Prompt 08 — Spieler steckt nicht mehr im Boden, Third-Person-Kamera + Maus-Steuerung

> Unabhängig von 05–07. Fasst `PlayerController`, `PlayerAvatar`, `PlayerAvatarFactory`, `PCInputService`,
> `IInputService`, `PickupInputHandler`, `CoralPlantHandler`, `DialogCameraDirector` und `Riff.unity` (FishPlayer +
> MainCamera) an — nicht parallel zu einem Prompt laufen lassen, der diese Dateien ändert.

## Kontext

Lies `CLAUDE.md` (Abschnitte „PC-Eingabe“, „Endlosspiel + Spielstände“ → Spieler-Tier/`PlayerAvatar`,
„RPG-Gespräche“ → Kamera) und die Klassen oben.

**Play-Test des Nutzers:** Der Spieler-Charakter hängt halb im Boden (gut zu sehen im Dialog-Shot mit Krabbe Kalle:
vom Fisch ragt nur der Rücken aus dem Sand). Die Kamera zeigt ihn nicht zuverlässig. Die Steuerung ist unüblich
(A/D drehen, W/S vor/zurück, Maus ohne Einfluss auf die Richtung).

**Ursachen im Code (vor dem Ändern selbst bestätigen):**
1. `PlayerController.Update` setzt `newPos.y = SampleTerrainHeight(newPos)` — der **Pivot** des Spielers liegt exakt
   auf dem Terrain. Alles, was am Modell unter dem Pivot liegt, steckt im Boden. Dasselbe in `Restore`.
2. `PlayerAvatarFactory.BuildVisual` zentriert das Tiermodell über seine Mesh-Bounds **auf** dem Parent
   (`localPosition = -(rotation * bounds.center * factor)`) → die untere Hälfte jedes Avatars liegt unter dem Pivot,
   also unter dem Terrain. Beim eigenen Fischmodell prüfen, wo dessen Pivot sitzt.
3. Kein Bodenabstand, keine Kollision (Transform wird direkt gesetzt), Hänge/Felsen werden nicht berücksichtigt —
   `SampleHeight` an einem Punkt reicht bei langen Tieren (Hai, Mantarochen) nicht.
4. Die Hauptkamera ist Kind von `FishPlayer` mit fester lokaler Pose (nur `cameraDistanceScale`): keine Kollision mit
   Terrain/Felsen, keine Mindesthöhe, Rahmung unabhängig von der Avatar-Größe.
5. Steuerung: `_angle += horizontal * speed` (A/D dreht), keine Maus-Eingabe für Richtung, kein Strafen, keine
   Höhensteuerung.

## Ziel

Der Spieler-Charakter ist in jeder Situation (Laufen, Stehen, Hang, Dialog, Laden eines Spielstands, jedes
`PlayerAnimal`, jede `PlayerLook`-Größe 80–125 %) vollständig über dem Boden und gut im Bild. Steuerung nach
üblichem Third-Person-Standard: **Maus = Blick-/Schwimmrichtung, WASD = vor/zurück/seitwärts.**

## Aufgabe

### 1. Bodenabstand — eine Stelle, aus den sichtbaren Bounds

- Führe eine reine Rechenklasse ein (pure C#, z. B. `PlayerGroundingMath` oder `SwimMotionMath`, Ort nach den
  Projektregeln), die aus Avatar-Bounds (lokal zum Spieler, nach Größe/Look), Terrain-Höhen und Konfiguration die
  minimale Pivot-Höhe berechnet: **Unterkante der Bounds + `groundClearance` ≥ Boden** — nicht der Pivot.
- Mehrere Höhenproben über den Grundriss des Tiers (z. B. Bug, Heck, Mitte, links/rechts aus den Bounds,
  rotiert mit der Ausrichtung), Maximum nehmen; Terrain-Höhe weiter über `SampleHeight`. Bei Hängen den Körper
  optional leicht an der Neigung ausrichten (begrenzt), aber nie so, dass das Heck eintaucht.
- `PlayerAvatar` meldet nach dem Aufbau seine lokalen Bounds (eigenes Fischmodell **und** Katalog-Avatar, inkl.
  `PlayerLookApplier.ApplyScale`). Entscheide, ob `PlayerAvatarFactory` das Modell weiter zentriert oder die
  Unterkante auf den Pivot legt — begründe kurz; die Rechnung oben muss in beiden Fällen stimmen.
- Kollision mit sichtbaren Hindernissen (Felsen, Riff-Meshes): prüfen, was es in der Szene gibt. Hinweis: die
  Riff-Gruppen enthalten unsichtbare Blocker-Cubes (bis 80 m breit) — herausfinden, ob sie den Spieler blocken
  sollen (dann als Grenze behandeln) oder nur Altlast sind (dann ignorieren, wie es `DialogCameraDirector` und
  `AnimalSteering` schon tun). Empfehlung: Bewegung per SphereCast/CapsuleCast oder `CharacterController`, kein
  Rigidbody-Physik-Schwimmen. Entscheide und begründe.
- Spielstände: `Restore` setzt die geladene Position über dieselbe Bodenregel (alte Saves haben y = Boden →
  automatisch angehoben, keine Migration nötig; falls doch, nur über `SaveGameMigrations`).

### 2. Steuerung nach Standard

- **Maus** dreht Gieren (Yaw) und Nicken (Pitch) der Blickrichtung. **WASD/Pfeile:** W/S vor/zurück entlang der
  Blickrichtung, A/D seitwärts. Beschleunigen/Abbremsen weich (SmoothDamp o. ä.), kein Ruckeln bei 30 FPS.
- **Schwimmen in 3D:** Schwimmende Tiere (Fisch, Schildkröte, Mantarochen, Hai) folgen dem Pitch beim
  Vorwärtsschwimmen (nach oben schauen + W = aufsteigen), zusätzlich optional Leertaste hoch / Strg (oder C) runter.
  Pitch begrenzen (z. B. ±70°). Höhe nach unten durch die Bodenregel, nach oben durch eine Obergrenze (z. B.
  `UnderwaterConfig.surfaceHeight` minus Rand oder eine eigene max. Höhe über Grund) — nie aus dem Wasser.
  Die Krabbe als Spieler-Tier bleibt am Boden (Pitch dreht nur die Kamera). Per-Tier-Verhalten aus dem
  `PlayerAnimalCatalog` (neues Feld, z. B. `grounded`) statt `switch` im Controller.
- **`_angle` bleibt die einzige Quelle des Yaw** (Dialog-Drehung `TurnTowardsDialogPartner`, Speichern `heading`).
  Pitch dazu; prüfen, ob er gespeichert werden muss (eher nein).
- **Cursor:** Maus-Blick braucht einen gesperrten Cursor, Aufheben (`GetPointerRay`) und Pflanzen
  (`CoralPlantHandler`, `Input.mousePosition`) zielen aber bisher mit dem freien Mauszeiger. Empfehlung:
  Cursor gesperrt + dezentes Fadenkreuz in Bildmitte, `GetPointerRay` liefert dann den Strahl durch die Bildmitte
  (eine Stelle, `PCInputService`); `CoralPlantHandler` nutzt dafür ebenfalls `IInputService.GetPointerRay` statt
  eigenem `ScreenPointToRay(Input.mousePosition)`. Cursor frei und sichtbar, sobald Inventar, Dialog, Tauschmenü,
  Pause-Menü oder Hauptmenü offen sind (Ableitung aus `IsMovementEnabled` bzw. einem eigenen
  `ICursorService`/Zustand — **eine** Stelle, die den Cursor setzt, nicht jede View). Alternative prüfen und
  verwerfen oder wählen: „rechte Maustaste halten = umsehen“ — kollidiert mit Rechtsklick = Pflanzen.
- `IInputService`: neue Methoden (z. B. `GetLookDelta()`, `GetVerticalSwimAxis()`), nur über das Interface lesen.
  `GetMovementAxis` bleibt (x = seitwärts, y = vor/zurück). Bestehende Belegungen nicht brechen: E (Interagieren,
  im Inventar Reiter), Q (Inventar), Tab/I, Esc, Leertaste in Dialog/Tausch, M/Z auf der Karte, Mausrad-Klick
  (Korallen-Ring). Mausrad im Spiel: optional Kamera-Zoom, aber nicht, wenn der Korallen-Ring offen ist
  (dort wählt das Mausrad).
- **Einstellungen:** Maus-Empfindlichkeit + „Y invertieren“ als Zeilen im Einstellungs-Screen des Hauptmenüs
  (`MainMenuLines.SettingsRow`, `ISettingsStore`/`PlayerPrefsSettingsStore`) und — falls einfach — im Pause-Menü.

### 3. Third-Person-Kamera, die den Charakter immer zeigt

- Kamera folgt dem Spieler als eigener Rig (nicht mehr starres Kind) oder als Kind mit Pose, die jeden Frame in
  `LateUpdate` berechnet wird — entscheide; `UnderwaterCameraEffect`, `MarineSnowRenderer`, FMOD-Listener und
  `CameraHelper.Main` müssen auf derselben Kamera bleiben.
- Abstand/Höhe aus der Avatar-Größe (Bounds-Radius × Faktor, ersetzt `cameraDistanceScale` oder nutzt es als
  Faktor), Blickpunkt leicht über der Körpermitte, Charakter leicht unterhalb der Bildmitte, damit das Fadenkreuz
  frei bleibt (oder Schulter-Versatz — entscheide).
- **Kollision:** SphereCast vom Blickpunkt zur Wunschposition gegen Terrain + sichtbare Collider (Blocker-Cubes und
  Trigger ignorieren, Regel aus `DialogCameraDirector` wiederverwenden statt kopieren — ggf. in eine gemeinsame
  Helferklasse ziehen), Kamera wird herangezogen, schnell rein, langsam wieder raus. **Mindesthöhe über Terrain**
  an der Kameraposition. Wird der Abstand kleiner als der Körper, Avatar-Renderer ausblenden/ausfaden statt durch
  ihn hindurchzuschauen.
- `DialogCameraDirector` muss weiter funktionieren: Übergabe sauber (er überschreibt die Pose im Dialog; danach
  übernimmt der Follow-Rig ohne Sprung — Blend). Die Dialog-Shots rechnen mit der Spielerposition; prüfen, ob
  `DialogShotMath` die Avatar-Bounds kennt, damit der Spieler-Close-up nicht in den Boden zielt.
- Tuning in einem ScriptableObject (`PlayerCameraConfig`/`PlayerMotionConfig` in `Core/Config`, Asset unter
  `Assets/Settings/`, per `GameLifetimeScope` registriert, ohne Asset Defaults + Warnung wie bei den anderen
  Configs).

### 4. Szene + Editor

- Editor-Menü `Riff → Setup Player Controls` (reproduzierbar, idempotent): Config-Asset anlegen (nie
  überschreiben), Kamera-Rig in `Riff.unity` aufbauen/umhängen, Felder zuweisen, Fadenkreuz am HUD-Canvas anlegen.
  Danach Szene speichern. `FreeCam` (Infrastructure) prüfen — darf nicht mit dem neuen Cursor-Lock kollidieren.
- `MainMenu.unity` ist nicht betroffen, außer dem Cursor (dort immer frei).

### 5. Tests (EditMode, pure C#)

- Bodenregel: Pivot-Höhe bei flachem Boden, Hang, Stufe unter Bug/Heck, alle Avatar-Größen inkl. Look-Skalierung,
  Avatar zentriert vs. Unterkante auf Pivot, nie unter `bounds.min.y + clearance`.
- Bewegung: WASD relativ zur Blickrichtung (A/D seitwärts, nicht drehen), Pitch-Grenze, Aufsteigen mit Pitch,
  Obergrenze, `grounded`-Tier bleibt am Boden.
- Kamera: Heranziehen bei Hindernis, Mindesthöhe, Abstand skaliert mit Bounds, Glättung ohne Überschießen.
- Bestehende Tests (`DialogShotMathTests`, `SaveContributorTests` → `PlayerController`-Roundtrip) grün halten.

### 6. Doku

- `CLAUDE.md`: Tabelle „PC-Eingabe“ (Maus, WASD, Hoch/Runter, Cursor-Regel, Fadenkreuz), neuer Eintrag in
  „Geplante Features“ mit Entscheidungen + Editor-Reihenfolge, neue Klassen in der Architektur-Übersicht.
- Memory: `architecture_refactor_state.md` (neue Klassen), `vcontainer_bindings.md` (neue Config/Services).
- `docs/Prompts/STATUS.md` ergänzen.

## Nicht-Ziele

- Keine neuen Tiermodelle/Animationen, kein Umbau des Dialogsystems über die Kamera-Übergabe hinaus.
- Keine Rigidbody-Physiksimulation des Spielers, kein neues Input-System-Paket (alter `Input`-Manager bleibt).

## Abnahme (Play-Test im Editor, bitte beschreiben, was nicht geprüft werden konnte)

- Fisch, Krabbe, Schildkröte, Mantarochen, Hai als Spieler-Tier, jeweils bei 80 % und 125 %: nie im Boden, auch am
  Hang und direkt nach dem Laden eines Spielstands.
- Dialog mit Krabbe Kalle: Spieler komplett sichtbar über dem Sand (der Shot aus dem Play-Test).
- Kamera an Felswand/unter Überhang: zieht heran, geht nicht durchs Terrain.
- Maus dreht, WASD bewegt relativ zur Blickrichtung; Inventar/Dialog/Tausch/Pause geben den Cursor frei und sperren
  die Blicksteuerung; danach wieder gesperrt.
- Linksklick hebt Müll im Fadenkreuz auf, Rechtsklick pflanzt am Fadenkreuz.
