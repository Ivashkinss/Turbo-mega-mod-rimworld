# CodexGearUxAuditR3

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexGearUxAuditR3.json`.

## Цель

Провести повторный аудит R3 2-го этапа **v0.22** (фильтры доступности и сравнение в справочнике снаряжения + пресеты, индикатор склада и заказ недостающего в окне униформы) после закрытия последнего блокера R2 из `Tools/Build/CodexGearUxAuditR2/REPORT.md` и вынести вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что исправлено после R2

- **Блокер R2 (`Source/GearCraftUtility.cs`, `CountQueuedOnBenches` для `BillRepeatModeDefOf.TargetCount`):**
  - В `Source/GearCraftUtility.cs:105–133` для `prod.repeatMode == BillRepeatModeDefOf.TargetCount`:
    - проверяется `prod.recipe.AvailableNow`, `prod.Map != null`, `prod.recipe.WorkerCounter != null && counter.CanCountProducts(prod)`;
    - фактическое число произведённых предметов считается штатным счётчиком конкретного задания: `int current = counter.CountProducts(prod)`;
    - состояние паузы вычисляется в точном соответствии с `Bill_Production.ShouldDoNow()` без мутации `prod.paused` (`pauseWhenSatisfied`, `targetCount`, `unpauseWhenYouHave`);
    - к числу ожидаемых заказов добавляется дефицит `prod.targetCount - current` только когда `!effectivelyPaused && current < prod.targetCount`.
  - В `Tests/InGameGearUxProbe.cs:159–238` добавлены 3 живых сценария для `TargetCount`:
    1. `TargetCountEquippedByOtherPawnNotSatisfied`: у `pawnA` надета винтовка (`includeEquipped = true`, `targetCount = 1`, на складе `0`) -> `CountQueuedOnBenches == 0`, `IsSatisfiedForLoadout(map, pawnB, scar) == false`, `QueueMissingLoadoutSlots(map, pawnB, ...)` ставит отдельный заказ (`tq1 == 1`).
    2. `TargetCountPausedUntilUnpauseThreshold`: заказ на паузе (`pauseWhenSatisfied = true`, `targetCount = 3`, `unpauseWhenYouHave = 0`, `paused = true`) при 1 надетой винтовке возвращает `0` и `IsSatisfied == false`; после снятия винтовки (`current == 0 <= unpauseWhenYouHave`) возвращает `3` и `IsSatisfied == true`.
    3. `TargetCountRespectsSpecificStockpileZone`: при заданной конкретной зоне склада (`bill.SetIncludeGroup(zone.GetSlotGroup())`) предмет вне зоны не уменьшает `CountQueuedOnBenches` (`1`), а запрещённый предмет внутри этой зоны учитывается `WorkerCounter` (`CountQueuedOnBenches == 0` и `IsSatisfiedForLoadout == false`, т.к. предмет запрещён для экипировки).

## Доказательства и единый SHA `9b478530f85e4f6004bd56f88451f63a8c718e928720d5f5713dc7d05360f7df`

- `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`: `checked 3042 references, missing 0`.
- `GearUx.xml`: `EN=30 RU=30 DIFF=0`.
- `git diff --check HEAD`: `0`.
- Все 5 живых наборов пройдены на одном `SHA-256` (`9b478530f85e4f6004bd56f88451f63a8c718e928720d5f5713dc7d05360f7df`) с `runtimeErrors=0`, `unresolvedReferences=0`, `gpuLost=false`:
  - `TestRuns/LiveGearUx-20261213-004207-591/Summary.json` (`20/20`)
  - `TestRuns/Equipment-FullSet-20261213-004308/Result.json` (`65/65`)
  - `TestRuns/ColonyRoles-FullSet-20261213-004642/Result.json` (`46/46`)
  - `TestRuns/LiveGarrisonUx-20261213-004822-506/Summary.json` (`28/28`)
  - `TestRuns/LiveSaveFixtures-20261213-004926/Summary.json` (`4/4`: `Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`)

## Разрешённые пути записи

- `Tools/Build/CodexGearUxAuditR3/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexGearUxAuditR3.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexGearUxAuditR3/REPORT.md` (до ~50 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1` и `git diff --check HEAD`.
3. Подтверждение закрытия блокера R2 (`TargetCount`) и сводку по всем 5 прогонам на едином `SHA-256`.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
