# TrafficProbeGaps — два сценария нападения на караван трафика

kind: implement + run · assignee: gemini (Antigravity) · после FlakyProbes

Source/WorldTrafficInteraction.cs (Claude, 22.11) блокирует нападение кнопкой с причиной (AttackBlockReason), но два случая проверены только чтением кода. Добавь их в Tests/InGameWorldTrafficInteractionProbe.cs (только тесты, код мода не менять, если не найдёшь ошибку — тогда минимальная правка и объяснение):
1. **Перемирие:** фракция каравана под временным нейтралитетом сюжета (StoryRelationRestorer.Instance.AcquireTruceLease, затем ReleaseLease) → кнопка нападения выключена с текстом TMM_TrafficAttackBlockedTruce, ExecuteAttack возвращает null, ничего не изменилось (маршрут, пешки, goodwill).
2. **Нет свободного тайла:** караваны на тайле поселения, все соседние заняты/непроходимы (подбери тайл или временно займи соседей своими объектами мира и убери после) → кнопка выключена с TMM_TrafficAttackBlockedNoTile, ничего не изменилось.
Новые поля в отчёт пробы и в EvaluateMainPassed.
## Проверка
WorldTrafficInteraction 2 прогона подряд зелёные, плюс WorldTraffic fresh + reload, 0 ERROR.
- Перед запуском игры: `Get-Process RimWorld` пуст. Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Окна игры за краем экрана держит `Tools/hide_test_windows.ps1` — запусти в фоне, если не работает.
- Если правишь `Source/`, сначала `./Tools/build_assembly.ps1`, потом все прогоны на этой DLL (SHA256 в отчёт).
- Не коммитить: коммитит Claude. Не трогать задачи, помеченные accepted (в т.ч. AtomicityFix — её доделал Claude).
Сдача: Tools/Build/GeminiTrafficProbeGaps/REPORT.md.