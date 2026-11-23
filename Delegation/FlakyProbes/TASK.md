# FlakyProbes — найти причины нестабильных проб

kind: implement + run · assignee: gemini (Antigravity)

На итоговой DLL 23.11 эти пробы иногда падают, а при повторе проходят. Нестабильная проба бесполезна как ворота выпуска. Для каждой: найди причину по логам и коду, сделай пробу детерминированной; если причина в коде мода — минимальная правка в Source/ с объяснением.

1. **StoryEngine reload, ChoiceAppliedOnceAfterLoad**: ожидалось +15 к отношениям с Небесами, было +17 (TestRuns/StoryEngine-FullSet-20261123-005*). Откуда +2 внутри одного вызова 	rust() (Tests/InGameStoryEngineProbe.cs:223–228)? Это может быть настоящая ошибка (двойное начисление, бонус от черт/ранга) — выясни.
2. **VehicleRaid, isitTradeSessionOpened=false** (TestRuns/VehicleRaid-FullSet-20261123-011558): почему не открылась торговля с грузовиком (переговорщик выбит рейдом? нет способного пешехода?). Сделай сценарий визита независимым от рейда.
3. **Legendary** (TestRuns/Legendary-FullSet-20261123-005305): провальной проверки в LegendaryProbe.json не видно — найди в stdout.log/Result.json, что именно уронило набор.
4. **RegionalWorld reload, Real visited maps lost** (Tests/InGameRegionalWorldProbe.cs:101): карта поселения без колонистов, вероятно, убирается игрой до сохранения. Удержи её на время пробы штатным способом.

## Проверка
Каждый из четырёх наборов — 3 прогона подряд зелёные (для StoryEngine и RegionalWorld — fresh + reload), 0 ERROR.
- Перед запуском игры: `Get-Process RimWorld` пуст. Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Окна игры за краем экрана держит `Tools/hide_test_windows.ps1` — запусти в фоне, если не работает.
- Если правишь `Source/`, сначала `./Tools/build_assembly.ps1`, потом все прогоны на этой DLL (SHA256 в отчёт).
- Не коммитить: коммитит Claude. Не трогать задачи, помеченные accepted (в т.ч. AtomicityFix — её доделал Claude).
Сдача: Tools/Build/GeminiFlakyProbes/REPORT.md — по каждому пункту причина, правка, 3 прогона с SHA256 DLL, «Куда смотреть Claude».
**Подсказка Codex (FinalRecheck017, п.6):** +17 вместо +15 объяснимо ванильным `CalculateAdjustedGoodwillChange`: при движении к NaturalGoodwill добавляется округлённые 25% от меньшего из (расстояние, дельта). Проверь начальное и natural goodwill; в пробе сравнивай с ожидаемым скорректированным значением и отдельно — нулевой эффект повторного вызова.
