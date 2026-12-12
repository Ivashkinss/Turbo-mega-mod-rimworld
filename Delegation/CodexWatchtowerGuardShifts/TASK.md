# CodexWatchtowerGuardShifts

kind: implement · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexWatchtowerGuardShifts.json`, а итоговый отчёт — в `Tools/Build/CodexWatchtowerGuardShifts/REPORT.md`.

## Цель

Реализовать в цикле **0.21** автоматическое несение караула и посменную вахту на сторожевых вышках (`TMM_Watchtower2Story`, `TMM_Watchtower3Story`) в единой экосистеме с работой `TMM_Patrol`, существующим компонентом `CompWatchtower` и штатной прерываемостью задач.

## Архитектура и требования

1. **Постоянное состояние и смены караула (`Source/Watchtower.cs` / `Source/WatchtowerGuard.cs`):**
   - Добавить компонент карты (или расширить `CompWatchtower`, сохранив полную обратную совместимость со старыми сохранениями без полей караула): список назначений колонистов на конкретную вышку (`Building tower`, `Pawn pawn`, `shiftStartHour`, `shiftEndHour`, `allowDuringAnything`, `PatrolThreatMode threatMode` — переиспользовать проверенную логику смен и расписания из `Source/ColonyPatrol.cs` без дублирования).
   - На каждой смене учитывать:
     - пресеты времени (`24ч`, `Дневная 06–18`, `Ночная 18–06`, `Утренняя 06–14`, `Вечерняя 14–22`), режим расписания (`Всё и Работа` vs `Только Работа`), режим угроз (`Перехват с поста` / `Тревога и отход` / `Штатно`).
     - один колонист одновременно может быть закреплён только за одной вышкой (при переназначении на новую вышку — переносится); очистка мёртвых/уничтоженных/посторонних пешек и удалённых вышек в `PostLoadInit` и `PostDestroy`/`PostDeSpawn` без висячих `Scribe`-ссылок.
2. **Работа, `WorkGiver` и `JobDriver`:**
   - Добавить `Defs/WorkGiverDefs/WorkGivers_WatchtowerGuard.xml`:
     - `WorkGiverDef` `TMM_WatchtowerGuard` (`workType: TMM_Patrol`, `priorityInType: 110` — выше пешего патруля `100`, чтобы активная вахта на вышке имела приоритет перед обходом, а вне смены боец мог переходить к другим задачам).
     - `JobDef` `TMM_WatchtowerGuardPost`.
   - Добавить русские `DefInjected` (`WorkGiverDef` и `JobDef`) и ключи в `Languages/English/Keyed/Watchtower.xml` и `Languages/Russian/Keyed/Watchtower.xml` (все пользовательские строки только через `.Translate()`).
   - `WorkGiver_WatchtowerGuard` / `JobDriver_WatchtowerGuard`:
     - выдаёт задачу, только если пешка жива, не ранена, не в ментальном срыве, в активной смене, режим расписания разрешает вахту (кроме `Sleep`/`Joy` вне рабочих часов и с учётом `allowDuringAnything`), на вышке `parent.Faction == Faction.OfPlayer`, есть свободная стоячая клетка внутри `tower.OccupiedRect()`, не занятая другим часовым в пределах `CompProperties_Watchtower.maxOccupants`.
     - пешка подходит к свободной клетке вышки, резервирует клетку (не ломая проход/работу других часовых этой же вышки!), стоит на посту, получает `TMM_WatchtowerElevation_*` от `CompWatchtower` и периодически перепроверяет дерево работ (`CheckForEndNewJob` / интервальная уступка еде, сну, тушению пожара, лечению, призыву `Drafted`, истечению смены или разрушению вышки).
     - **Автобой с вышки:** в режиме угроз `Engage` на посту часовой автоматически атакует враждебные цели в зоне повышенной дальности и видимости вышки (включая стрельбу поверх `maxOverlookedWalls` непокрытых стен через `WatchtowerUtility`), **не сходя с вышки** (`JobDriver`/верб без покидания клетки вышки; для безоружных или `AlertAndRetreat` — предупреждение игроку с защитой от спама и отход/сигнал).
3. **Интерфейс (`Dialog_WatchtowerGuards`):**
   - Добавить на `CompWatchtower` (`CompGetGizmosExtra`, только для `Faction == Faction.OfPlayer`) гизмо «Часовые вышки» (`TMM.Watchtower.GuardsGizmo`), открывающий окно `Dialog_WatchtowerGuards` (список подходящих колонистов, статус вахты/лимит мест `Active/Max`, переключение смен, режима расписания, угроз и снятие назначения — в стиле `Dialog_ColonyPatrolManager` и с отображением конфликтов расписания `Сон`).
   - В `CompInspectStringExtra` показывать число назначенных часовых/активных смен кратко, не ломая существующий формат проверки `Watchtower` (`{0} ярус | на вышке {1}/{2} | +{3} дальн.`).

## Живые проверки (обязательно)

1. Напиши изолированную пробу `Tests/InGameWatchtowerGuardProbe.cs` и скрипт `Tools/test_live_watchtower_guard.ps1`:
   - Обязательный строгий фильтр логов (`Could not find think node with key|Could not resolve cross-reference|Could not resolve reference to object with loadID|Could not find class|missing reference|Failed to load reference|Could not load reference`) + `runtimeErrors=0` + `gpuLost=false`.
   - Проверки fresh + reload в реальной игре:
     - русские и английские ключи/DefInjected загружены без ошибок;
     - смена дня/ночи: в 10:00 на пост заходит дневной часовой и получает `TMM_WatchtowerElevation_*`, в 20:00 — сменяется ночным;
     - бой с вышки: стрелок на 2/3-ярусной вышке в режиме `Перехват` автоматически открывает огонь и наносит урон врагу **за стеной**, не сходя с клетки вышки;
     - уступка расписанию `Sleep` и лимит `maxOccupants` (при назначении 3 часовых на 2-местную вышку внутри стоят максимум 2);
     - открытие `Dialog_WatchtowerGuards` (`UI` проверка без исключений);
     - сохранение и перезагрузка во время активной ночной смены (состояние назначений, смен, позиции на вышке и продолжение вахты без висячих `Scribe`-ссылок);
     - снос вышки во время активной смены чисто снимает назначение и hediff без ошибок.
2. Собери **единую** `Assemblies/TurboMegaMod.dll` (`.\Tools\build_assembly.ps1`) и прогони на этом одном итоговом SHA-256:
   - `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`);
   - `.\Tools\test_live_watchtower_guard.ps1` (fresh + reload);
   - `.\Tools\test_live_watchtower.ps1`;
   - `.\Tools\test_live_patrol_shifts.ps1`;
   - `.\Tools\test_live_patrol_threats.ps1`;
   - `.\Tools\test_component.ps1 -Component FactionApparel -FullSet -UseBuiltAssembly`.
3. Убедись, что `Assemblies/TurboMegaMod.TestProbe.dll` удалена, процессы `RimWorld` закрыты, а все JSON/лог-результаты привязаны к финальному SHA-256 DLL.

## Ограничения и формат сдачи

- Запрещено изменять `Delegation/QUEUE.json`, пакет Неона (#86), делать `git commit` / `git push` или использовать inline `[Reflection.Assembly]::LoadFrom`.
- В `Tools/Build/CodexWatchtowerGuardShifts/REPORT.md` приведи итоговый `SHA-256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1`, таблицу прогонов с профилями, числом проверок, `runtimeErrors`, `unresolvedReferences` и перечень изменённых/новых файлов.
