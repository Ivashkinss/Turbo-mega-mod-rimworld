# CodexV023OptimizationUxAuditR2

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexV023OptimizationUxAuditR2.json`.

## Цель

Провести повторный аудит R2 этапа **v0.23 Stage 1 (оптимизация и визуальное/UX-улучшение)** после устранения всех 3 UI-дефектов и обоих уточнений тестов из `Tools/Build/CodexV023OptimizationUxAudit/REPORT.md`, и вынести однозначный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что исправлено после R1

1. **Блокер #1 — баланс `BeginScrollView`/`EndScrollView` при двойном клике (`Source/Dialog_UniformGearPicker.cs`):**
   - `apply`, `Close()` и `return` вынесены строго ПОСЛЕ `Widgets.EndScrollView()` (внутри цикла сохраняется `doubleClicked = def; break;`).
   - В `Tests/InGameGearUxProbe.cs` добавлена проверка двойного клика с прокруткой (`SetScrollForTest(12f)` + `QueueTestDoubleClick(armor)`): `PickerDoubleClickAppliesOnceAfterEndScrollView=True (closed=True,count=1,applied=TMM_Apparel_HeavyEodArmor)`, `runtimeErrors=0`.
2. **Блокер #2 — актуальный статус служб на паузе (`Source/ComplexReceptionUI.cs`, `Source/ComplexServicesDialog.cs`):**
   - В `ComplexReceptionUI` добавлены лёгкие методы с кэшированной рефлексией `IsGuestsWelcome(Map)` и `IsClinicOpenNow(Map)`.
   - В `Dialog_ComplexServices` удалены 120-тиковый `cachedStatus`/`lastStatusTick` и вызов `ServiceReadinessData.Gather` — статус отеля и клиники читается напрямую каждый кадр даже на паузе без смены вкладки.
   - В `Tests/InGameServiceReadinessProbe.cs` добавлена проверка мгновенного обновления `IsGuestsWelcome` и `IsClinicOpenNow` при переключении на паузе.
3. **Блокер #3 — сброс кэша чёрного списка (`Source/GuestDossierDialog.cs`):**
   - Выделены `InvalidateCache()` и `EnsureRows(GuestDossiers book)`. После `book.SetBlocked(...)` кэш немедленно сбрасывается и пересобирается; если текущий гость выпал из фильтра `Blocked` (`filter == 2`), `selected` очищается.
   - В `Tests/InGameDossierProbe.cs` добавлена проверка разблокировки в фильтре `Blocked` с уменьшением счётчика и достижением `0` (пустого списка) после снятия всех блокировок.
4. **Уточнения тестов:**
   - `Tests/InGameServiceReadinessProbe.cs:97`: `employee.company = false` оставлен при включении приоритета `CompanyRules.Work` (`hostsReady == 1`).
   - `Tests/InGameGearUxProbe.cs`: `PickerAvailabilityFiltersWork` теперь проверяет точный состав выборок (`all={coat,armor}`, `stock={coat}`, `craft={armor}`).

## Доказательства на едином `SHA-256` `495f44836228cb3724f91c7742223a7b7de31c80278410a4c562d90b6a041a6b`

- `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`: `checked 3080 references, missing 0`.
- `UiPolish.xml`: `EN=29 RU=29 DIFF=0`.
- `git diff --check HEAD`: `0`.
- Изменений схемы `Scribe` и новых производственных патчей `Harmony` нет.
- Все 8 живых наборов пройдены на одном `SHA-256` (`495f44836228cb3724f91c7742223a7b7de31c80278410a4c562d90b6a041a6b`) с `runtimeErrors=0`, `unresolvedReferences=0`, `gpuLost=false`:
  - `TestRuns/LiveGearUx-20261227-113427-343/Summary.json` (`30/30`)
  - `TestRuns/Equipment-FullSet-20261227-113550/Result.json` (`66/66`)
  - `TestRuns/ColonyRoles-FullSet-20261227-113936/Result.json` (`46/46`)
  - `TestRuns/StoryEngine-FullSet-20261227-114121/Result.json` (`54/54`)
  - `TestRuns/ServiceReadiness-FullSet-20261227-114352/Result.json` (`38/38`)
  - `TestRuns/Dossier-FullSet-20261227-114547/Result.json` (`30/30`)
  - `TestRuns/LiveGarrisonUx-20261227-114733-424/Summary.json` (`28/28`)
  - `TestRuns/LiveSaveFixtures-20261227-120442/Summary.json` (`4/4`: `Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`)

## Разрешённые пути записи

- `Tools/Build/CodexV023OptimizationUxAuditR2/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexV023OptimizationUxAuditR2.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexV023OptimizationUxAuditR2/REPORT.md` (до ~50 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1` и `git diff --check HEAD`.
3. Подтверждение закрытия всех 3 блокеров R1 и сводку по всем 8 прогонам на едином `SHA-256`.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
