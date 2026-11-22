# TrafficInteractionReview — приёмка торговли и нападения на караваны трафика

kind: accept (read-only) · assignee: codex · после сброса лимита (вторник), до ~2%

Код: `Source/WorldTrafficInteraction.cs` (Neon 53, встроен Antigravity; не закоммичен — рабочее дерево). Отчёт: `Tools/Build/GeminiNeonTrafficInteraction/REPORT.md`. Тесты зелёные (WorldTrafficInteraction 8/8 + UI 10/10, WorldTraffic, RegionalWorld, OutpostCaravan fresh+reload).

## Смотри только риски
1. Торговля без карты: серебро и товар — нет ли дюпа/потери при отмене, при закрытии окна чужим модом (DynamicTradeInterface), при сохранении во время сделки.
2. Нападение: генерация боевой карты, перенос пешек и груза каравана трафика — нет ли пешек «в двух местах», утечек в WorldPawns, потерянного груза; смещение на соседний тайл, если на тайле есть MapParent.
3. Маршрут/склад `WorldTraffic` после нападения и после торговли — консистентен после save/load.
4. Враждебность: `GoodwillToMakeHostile`/`TryAffectGoodwillWith` — корректно ли для фракций с особыми правилами мода (Небеса/Ад, лиги, перемирия StoryRelationRestorer).

ПРИНЯТЬ / НЕ ПРИНИМАТЬ, P1 с конкретным сценарием и минимальной правкой. `Tools/Build/CodexTrafficInteractionReview/REPORT.md`. Код не менять.