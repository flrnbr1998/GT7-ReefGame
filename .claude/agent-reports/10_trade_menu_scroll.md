# 10 · Crafting-Menü scrollbar

## Ursache
`Assets/Editor/ReefTradeSetup.cs` (BuildPanel): "Window" mit `VerticalLayoutGroup` + `ContentSizeFitter`, Zeilen lagen in "Offers" direkt im Fenster, daher unbegrenztes Wachstum.

## Änderungen
- NEU `Assets/Scripts/Core/TradeWindowFit.cs` (`ListHeight`, `WindowWidth`, `ScrollToShow`, pure, NaN/negativ = 0).
- `Assets/Scripts/Core/Config/InventoryTheme.cs`: `tradeMaxHeightFraction` 0,9, `tradeMaxWidthFraction` 0,95 (nur neue Felder).
- NEU `Assets/Editor/EditorScrollView.cs` (`Create(parent, theme, anchorMin, anchorMax, padding)`, identisches Verhalten wie zuvor); `InventoryPanelSetup.CreateScrollView` delegiert dorthin, `CreateScrollbar` dort entfernt.
- `Assets/Editor/ReefTradeSetup.cs`: "OfferList" (LayoutElement) mit ScrollView; Content "Offers" (VerticalLayoutGroup + ContentSizeFitter) ist `_rowParent`; weist `_scroll`, `_listLayout`, `_window`, `_area` zu.
- `Assets/Scripts/Gameplay/ReefTradePanel.cs`: neue optionale Felder (null = altes Verhalten), `Fit()` (nach `SetOffers` und in `Update` bei geänderter Flächengröße), Liste oben + Reveal-Flag bei `SetTitle`, `SetSelectedOffer` scrollt minimal per `ScrollToShow`, Hover (`_hoveredIndex`) scrollt nie.
- NEU `Assets/Tests/EditMode/TradeWindowFitTests.cs` (14 Tests).

## Tests / Compile
- 14/14 grün unter Unity-Mono (Reflection-Runner). Compile fehlerfrei: gesamtes Core, gesamtes Gameplay (Stub für Antlr3-Usings in `RedComponentGrowth`/`TreeGrowth`), Tests. Editor: keine Fehler in `ReefTradeSetup`/`EditorScrollView`/`InventoryPanelSetup`; übrige Editor-Fehler nur `GameLifetimeScope`/`MainMenuLifetimeScope` (Assembly-CSharp nicht mitkompiliert).

## Abweichungen
- Zeilenoberkante im Content aus `-(row.localPosition.y + row.rect.yMax)` (pivot-unabhängig), wie vom Prompt als "besser" angedeutet.
- Hover-Sperre gilt nicht, solange das Reveal-Flag nach dem Öffnen aussteht (Öffnen hat Vorrang).
- Presenter, `IReefTradeView`, `PCInputService`, `ReefTradeOfferView` unverändert.

## Editor
**Riff → Setup Reef Trade** → Szene speichern.

## Play-Test
16:9, 21:9, kleines Game-View-Fenster, W/S über Listenanfang/-ende, Hover ohne Springen, Mausrad + Scrollbar, Fenster-Resize im Play-Mode, Fenster ≤ 90 % Höhe bei 1920×899 mit 7 Rezepten, Titel/Tastenleiste immer sichtbar. Nicht geprüft (kein Editor): Layout-Rebuild-Reihenfolge in `Fit()`.
