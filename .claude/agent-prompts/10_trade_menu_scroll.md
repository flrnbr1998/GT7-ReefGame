# 10 · Crafting-Menü scrollbar, passt in jede Fenstergröße

Bericht: `.claude/agent-reports/10_trade_menu_scroll.md`
Zuerst `.claude/skills/delegate/agent-rules.md` lesen, dann in `CLAUDE.md` den Abschnitt „Riff-Tauschstationen + Setzlinge“ und „Korallen craften statt wachsen“ (Grep `ReefTradePanel`).

## Soll
- Das Crafting-Fenster am Riff ist nie höher als **90 % der Canvas-Höhe** und nie breiter als **95 % der Canvas-Breite** (Default-Breite bleibt `tradeWindowWidth` 920). Titel, Tagline, Perlschnüre, Tastenleiste und ×-Button sind immer ganz sichtbar.
- Passen die Rezeptzeilen nicht hinein, scrollt **nur die Liste**: Mausrad über der Liste, Ziehen der Scrollbar (rechts, Stil wie Sammlung/Questlog: `card9`-Track in `theme.track`, Griff in `theme.brass`, 6 px breit, AutoHide). Passen sie hinein, ist das Fenster so hoch wie heute (keine leere Fläche, keine Scrollbar).
- Mindesthöhe der Liste: eine Zeile (`tradeRowHeight`) — auch in winzigen Fenstern.
- W/S wählt wie bisher; die gewählte Zeile wird dabei **ganz in den sichtbaren Bereich gescrollt** (minimal: nur so weit wie nötig, nach oben bzw. unten bündig). Mouse-Hover wählt weiter, scrollt aber **nie** (sonst Rückkopplung: Liste rutscht unter der Maus, nächste Zeile wird gehovert …).
- Beim Öffnen einer Station steht die Liste oben, danach wird die vom Presenter gewählte Zeile sichtbar gemacht.
- Ändert sich die Fenstergröße im laufenden Spiel (Game-View, Vollbild-Wechsel), passt sich das Fenster im nächsten Frame an.

## Bereits belegt
- Ursache: `Assets/Editor/ReefTradeSetup.cs:320-334` — „Window“ hat `VerticalLayoutGroup` + `ContentSizeFitter` (vertical PreferredSize), die Zeilen liegen in „Offers“ (`ReefTradeSetup.cs:351-358`, `VerticalLayoutGroup`, spacing 8) direkt im Fenster → wächst unbegrenzt. Screenshot des Nutzers: 1920×899, 7 Rezepte, Titel oben abgeschnitten.
- HUD-Canvas: `CanvasScaler` ScaleWithScreenSize 1920×1080, `matchWidthOrHeight` 0 (Riff.unity) → Canvas-Höhe in Einheiten ändert sich mit dem Seitenverhältnis. Der Panel-Root ist auf den Canvas gestreckt (`Stretch(root)`), seine `rect.height/width` sind also die verfügbare Fläche.
- View: `Assets/Scripts/Gameplay/ReefTradePanel.cs` (passiv, `IReefTradeView`; `_rowParent`, Zeilen gepoolt über `ReefTradeOfferView.Create`, Zeile hat `LayoutElement.minHeight = tradeRowHeight`, `ReefTradeOfferView.cs:134`). Presenter `ReefTradePresenter` ruft `SetOffers` und `SetSelectedOffer` — sowohl nach W/S als auch nach Hover (`_view.OnOfferHovered += Select`, `ReefTradePresenter.cs:65`).
- `GetTradeOfferNavigation` liest nur W/S/Pfeile, nicht das Mausrad (`PCInputService.cs:162`) → kein Konflikt mit dem ScrollRect.
- Vorhandene ScrollView-Bauweise: `InventoryPanelSetup.CreateScrollView` / `CreateScrollbar` (`Assets/Editor/InventoryPanelSetup.cs:1478-1526`, privat, nutzt das statische `_theme` der Klasse). Laufzeit-Beispiel für ScrollRect in einer View: `CollectionPanel._scroll` (`verticalNormalizedPosition = 1f`).

## Entscheidungen (verbindlich)
1. **Pure Regel in Core:** neue Datei `Assets/Scripts/Core/TradeWindowFit.cs`, `public static class TradeWindowFit`:
   - `float ListHeight(float contentHeight, float availableHeight, float chromeHeight, float maxFraction, float minListHeight)` → `Mathf.Clamp(contentHeight, 0, max(minListHeight, availableHeight * maxFraction − chromeHeight))`; liefert `contentHeight`, wenn es passt. Negative/NaN-Eingaben → als 0 behandeln.
   - `float WindowWidth(float preferredWidth, float availableWidth, float maxFraction)` → `min(preferredWidth, availableWidth * maxFraction)`, nie < 0.
   - `float ScrollToShow(float scrollOffset, float rowTop, float rowHeight, float viewportHeight, float contentHeight)` — Offset in Einheiten von oben (0 = ganz oben, max = `contentHeight − viewportHeight`, bei ≤ 0 immer 0); Zeile oberhalb → Offset = rowTop; unterhalb → rowTop + rowHeight − viewportHeight; schon ganz sichtbar → unverändert; Ergebnis geklemmt. Ist die Zeile höher als der Viewport: rowTop.
   - Kein UnityEngine außer `Mathf` (wie andere Core-Mathe-Klassen).
2. **Theme (nur neue Felder, keine Revision)** in `InventoryTheme` bei den anderen `trade*`-Feldern: `public float tradeMaxHeightFraction = 0.9f;` `public float tradeMaxWidthFraction = 0.95f;`
3. **Editor-ScrollView DRY:** neue Datei `Assets/Editor/EditorScrollView.cs`, `internal static class EditorScrollView` mit `public static (ScrollRect scroll, RectTransform content) Create(RectTransform parent, InventoryTheme theme, Vector2 anchorMin, Vector2 anchorMax, Vector4 padding)` — exakt das heutige Verhalten von `InventoryPanelSetup.CreateScrollView` + `CreateScrollbar` (Viewport mit transparentem raycastbarem Image + `RectMask2D`, rechter Rand 14, Content oben verankert, Clamped, Sensitivity 30, AutoHide-Scrollbar). Eigene private Rect-/Image-Helfer in der Klasse. `InventoryPanelSetup.CreateScrollView` ruft nur noch `EditorScrollView.Create(..., _theme, ...)` auf (Signatur der privaten Methode bleibt, alle 4 Aufrufer unverändert); `CreateScrollbar` dort entfernen, falls danach unbenutzt.
4. **Aufbau in `ReefTradeSetup.BuildPanel`:** statt „Offers“ direkt im Fenster: ein Kind „OfferList“ (RectTransform) an derselben Stelle der Window-Hierarchie mit `LayoutElement` (preferredHeight/minHeight werden zur Laufzeit gesetzt; im Editor initial `tradeRowHeight`), darin `EditorScrollView.Create(offerList, theme, Vector2.zero, Vector2.one, Vector4.zero)`; auf den Content kommen die bisherigen „Offers“-Einstellungen (VerticalLayoutGroup spacing 8, controlWidth/Height true, forceExpandWidth true, forceExpandHeight false) **plus** `ContentSizeFitter` vertical PreferredSize; Content heißt „Offers“. `_rowParent` = dieser Content. Neue serialisierte Felder am Panel zuweisen: `_scroll` (ScrollRect), `_listLayout` (LayoutElement von „OfferList“), `_window` (RectTransform „Window“), `_area` (RectTransform des Panel-Roots). Der `ContentSizeFitter` am Window bleibt. Das Menü bleibt idempotent (ersetzt das Panel wie bisher).
5. **Laufzeit in `ReefTradePanel`** (bleibt passiv, `IReefTradeView` unverändert):
   - Felder oben aus Punkt 4; alle optional (null → altes Verhalten ohne Scroll, kein Fehler — alte Szenen ohne Re-Setup laufen weiter).
   - `Fit()`: Content-Höhe = `LayoutUtility.GetPreferredHeight(content)` nach `LayoutRebuilder.ForceRebuildLayoutImmediate(content)`; Chrome = `LayoutUtility.GetPreferredHeight(_window)` − aktuelle `_listLayout.preferredHeight` (nach Rebuild des Fensters); `_listLayout.preferredHeight = _listLayout.minHeight = TradeWindowFit.ListHeight(content, _area.rect.height, chrome, theme.tradeMaxHeightFraction, theme.tradeRowHeight)`; Fensterbreite `_window.sizeDelta.x = TradeWindowFit.WindowWidth(theme.tradeWindowWidth, _area.rect.width, theme.tradeMaxWidthFraction)`. Aufrufen nach `SetOffers` und in `Update`, wenn sich `_area.rect.size` gegenüber dem letzten Fit geändert hat (Vergleich gecacht, keine Allokation je Frame).
   - `SetTitle` (= neue Station geöffnet) setzt `_scroll.verticalNormalizedPosition = 1f` und merkt „beim nächsten SetSelectedOffer sichtbar machen“.
   - Hover: `HandleHovered(index)` merkt `_hoveredIndex = index`, bevor das Event weitergereicht wird. `SetSelectedOffer(index)`: wenn `index == _hoveredIndex` → nicht scrollen und `_hoveredIndex = -1`; sonst gewählte Zeile per `ScrollToShow` sichtbar machen (Row-Top = −`row.anchoredPosition.y` − Pivot-Anteil, besser: aus `row.rect`/`localPosition` relativ zum Content; Offset ↔ `content.anchoredPosition.y` mit Content-Pivot oben). Vorher Layout von Content erzwingen, falls dirty.
6. Keine neuen Tasten, keine Änderung an Presenter/Service/Interfaces.

## Nicht
- Keine Änderung an `ReefTradePresenter`, `IReefTradeView`, `PCInputService`, `ReefTradeOfferView` (außer es ist zwingend — dann im Bericht begründen).
- Kein Seitenumbruch/Paging, kein horizontales Scrollen, keine Verkleinerung der Zeilen/Schrift.
- Szene `Riff.unity` nicht von Hand editieren (das erledigt das Menü im Editor).
- Andere Setup-Menüs als `ReefTradeSetup` und die DRY-Extraktion in `InventoryPanelSetup` nicht anfassen.

## Tests
`Assets/Tests/EditMode/TradeWindowFitTests.cs` (läuft offline unter Unity-Mono, nur Core):
- ListHeight: passt → contentHeight; zu groß → available × 0,9 − chrome; winzige Fläche → minListHeight; leere Liste → 0; negative Werte.
- WindowWidth: breit → 920; schmal → 95 %.
- ScrollToShow: schon sichtbar → unverändert; oberhalb → bündig oben; unterhalb → bündig unten; Zeile größer als Viewport → rowTop; Content kleiner als Viewport → 0; Klemmen an max.
- Konkreter Fall aus dem Screenshot: Canvas-Höhe 899, 7 Zeilen à 84 + 6×8 Abstand, Chrome ~190 → Liste < 899×0,9 − 190 und Fenster ≤ 809.

## Fertig, wenn
- Tests grün (offline), Compile-Check offline (Core → Gameplay → Tests → Editor) fehlerfrei.
- Bericht enthält: geänderte Dateien, Editor-Reihenfolge (**Riff → Setup Reef Trade** → Szene speichern), Abweichungen, Play-Test-Punkte (16:9, 21:9, kleines Game-View-Fenster, W/S über das Listenende, Hover ohne Springen, Mausrad, Fenster-Resize im Play-Mode).
