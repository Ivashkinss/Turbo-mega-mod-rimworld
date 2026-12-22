# CodexGearUxAuditR2

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexGearUxAuditR2.json`.

## Цель

Провести повторный аудит R2 2-го этапа **v0.22** (фильтры доступности и сравнение в справочнике снаряжения + пресеты, индикатор склада и заказ недостающего в окне униформы) после устранения всех 3 блокеров из `Tools/Build/CodexGearUxAudit/REPORT.md` и вынести вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что исправлено после R1

1. **Блокер #1 — слотовая группировка и дедупликация заказов на станках (`Source/GearCraftUtility.cs`, `Source/Dialog_UniformLoadout.cs`):**
   - В `GearCraftUtility` добавлены `CountQueuedOnBenches(Map, ThingDef)` (учитывает не приостановленные `Bill_Production` в режимах `RepeatCount`, `TargetCount` и `Forever`) и `IsSatisfiedForLoadout(Map, Pawn, ThingDef)` (экипировано / на складе / уже заказано на станке).
   - `QueueMissingLoadoutBills` теперь также проверяет `IsSatisfiedForLoadout`, исключая дублирование при повторных вызовах.
   - Добавлен `QueueMissingLoadoutSlots(Map, Pawn, IEnumerable<IEnumerable<ThingDef>>, BodyDef, out int queued, out int alreadyAvailable, out int unavailable)`: группирует альтернативы одного слота (совместимо по `CanWearTogether`), засчитывает весь слот как обеспеченный, если хотя бы одна альтернатива уже надета, есть на складе или заказана на станке, и ставит не более одного заказа на незакрытый слот. Явный ручной вызов `TryQueueCraftBill` по-прежнему добавляет отдельное задание.
   - В `Dialog_UniformLoadout` кнопка «Заказать недостающее» теперь вызывает `QueueMissingForMap` -> `BuildMissingSlotGroups()` -> `QueueMissingLoadoutSlots(...)` вместо плоского `apparel.Concat(weapons)`.
2. **Блокер #2 — динамическое обновление фильтра доступности (`Source/MainTabWindow_GearReference.cs`, `Source/Dialog_GearCompare.cs`):**
   - В `MainTabWindow_GearReference` добавлен `RefreshAvailabilityIfNeeded(bool force = false)` с отслеживанием `lastAvailabilityMap`, `lastAvailabilityRefreshTick` (~60 тиков) и `lastAvailabilityRealtime` (~1 сек). Вызывается при каждом `DoWindowContents` (когда активен фильтр доступности), при смене карты, а также принудительно (`force: true`) после заказа на станке из ПКМ-меню строки и из `Dialog_GearCompare.DrawItemHeader`.
   - Стек `Building_WorkTable.BillStack` при заполнении до `MaxBenchBills` (15) немедленно убирает предмет из `CraftableNow`.
3. **Блокер #3 — нулевой базовый уровень в сравнении (`Source/Dialog_GearCompare.cs`):**
   - В `AddStatMetric` для `isEquippedOffset == true` при наличии offset хотя бы у одного предмета недостающая сторона получает `0` (`FormatStatText` -> `"0"`) с расчётом дельты (например, `TMM_Apparel_HeavyEodArmor` `-0.22` vs `TMM_Apparel_OfficerGreatcoat` `0`, дельта `-0.22 кл/с`), тогда как по-настоящему неприменимые метрики (например, урон дальнего боя у ближнего оружия) сохраняют `"—"`. Добавлен `TryGetMetric(...)` для точной проверки в зонде.

## Доказательства и единый SHA `1daebb7b2b44a07c5d7aaed3cd0a228427b8ef6c83bbf77fa5bba4f741d18910`

- `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`: `checked 3034 references, missing 0`.
- `GearUx.xml`: `EN=30 RU=30 DIFF=0`.
- `git diff --check HEAD`: `0`.
- Все 5 живых наборов пройдены на одном `SHA-256` (`1daebb7b2b44a07c5d7aaed3cd0a228427b8ef6c83bbf77fa5bba4f741d18910`) с `runtimeErrors=0`, `unresolvedReferences=0`, `gpuLost=false`:
  - `TestRuns/LiveGearUx-20261213-001124-634/Summary.json` (`17/17`, включая тесты альтернатив в одном слоте, дедупликации повторного заказа, явного заказа, `-0.22` vs `0` в `Dialog_GearCompare`, спавна/удаления склада и переполнения 15/15 на верстаке при открытой вкладке)
  - `TestRuns/Equipment-FullSet-20261213-001227/Result.json` (`65/65`)
  - `TestRuns/ColonyRoles-FullSet-20261213-001604/Result.json` (`46/46`)
  - `TestRuns/LiveGarrisonUx-20261213-001804-150/Summary.json` (`28/28`)
  - `TestRuns/LiveSaveFixtures-20261213-001911/Summary.json` (`4/4`: `Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`)

## Разрешённые пути записи

- `Tools/Build/CodexGearUxAuditR2/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexGearUxAuditR2.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexGearUxAuditR2/REPORT.md` (до ~50 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1` и `git diff --check HEAD`.
3. Подтверждение закрытия всех 3 блокеров R1 и сводку по всем 5 прогонам на едином `SHA-256`.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
