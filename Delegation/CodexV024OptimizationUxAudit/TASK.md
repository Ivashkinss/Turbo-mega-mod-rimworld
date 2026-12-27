# CodexV024OptimizationUxAudit

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexV024OptimizationUxAudit.json`.

## Цель

Провести независимый аудит пакета **v0.24 (7 визуальных/UX и производительных улучшений)** без изменений схемы `Scribe` и без новых производственных патчей `Harmony`, и вынести однозначный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что изменено

1. **`Source/RecruitmentTerminal.cs` (`Dialog_RecruitmentTerminal`):**
   - `InitialSize` увеличен до `(780, 690)`.
   - `CycleXenotype` / `CycleSkill` заменены на `FloatMenu` (`OpenXenotypeMenu`, `OpenSkillMenu`) с пунктами `Any`/`None` и сортировкой по `LabelCap`.
   - Добавлена кнопка сброса фильтров (`TMM.UiPolish.RecruitReset`).
   - Добавлены кэш серебра (`GetCachedSilver`, 60 тиков + немедленная инвалидация при поиске/найме) и двуслотовый кэш карточек кандидатов (`CandidateCardCache`).
   - Карточка кандидата (`235f`): портрет `64x64` (`PortraitsCache.Get`), `Widgets.InfoCardButton`, иконка и подпись ксенотипа (при `ModsConfig.BiotechActive`), сетка топ-4 навыков `2x2` с иконками страсти (`ContentFinder<Texture2D>.Get("UI/Icons/PassionMinor"/"PassionMajor", false)` + null-guard) и цветовой градацией уровня, строка черт с тултипом.
2. **`Source/GuestNeedsDialog.cs` (`Dialog_GuestNeeds`):**
   - Ленивый кэш записей гостей (`RebuildCacheIfNeeded`, 60 тиков + немедленная пересборка по кнопке `Refresh` и переключению `Problems only`), безопасен для прямого вызова `DoWindowContents` без `PreOpen()`.
   - Панель инструментов: счётчик гостей и низких нужд (`< 0.35f`), фильтр `Problems only`, кнопка `Refresh`.
   - Карточки с цветными мини-полосками нужд (3 колонки: красный `< 0.20`, янтарный `0.20..0.45`, зелёный `>= 0.45`), динамическая высота и пропуск пустых строк Biotech-статусов (`Deathrest`/`Hemogen`/`GeneticSupply`).
   - Баланс `Widgets.BeginScrollView`/`EndScrollView` соблюдён.
3. **`Source/Dialog_StrategicOutpost.cs` (`Dialog_StrategicOutpost`):**
   - `InitialSize` увеличен до `(780, 600)`.
   - Верхний оформленный баннер (`Widgets.DrawMenuSection`) со специализацией/режимом и полосами уровня (`level/10`) и персонала (`PawnCount/MaxCapacity`).
   - Активная вкладка выделяется акцентным цветом `(0.45, 0.85, 0.72)` с восстановлением `GUI.color`.
   - Тело вкладок обёрнуто в `Widgets.BeginGroup(mainRect)` / `finally { Widgets.EndGroup(); }` с передачей `bodyRect(0, 0, mainRect.width, mainRect.height)` (исправлено наложение вкладок на заголовок).
   - Кэш списка продуктов `GetCachedProducts()` по `(outpost, specialization)` со сбросом при смене специализации, чередующиеся полосы (`Widgets.DrawAltRect`), hover-подсветка и иконки `Widgets.DefIcon` при `producedThingDef != null`.
4. **`Source/Dialog_WatchtowerGuards.cs` (`Dialog_WatchtowerGuards`):**
   - Кэш подходящих пешек (`EnsurePawnsCached`, 60 тиков + инвалидация при `Assign` и `SetShiftForTower`).
   - Сортировка: назначенные на текущую вышку -> `Shooting` по убыванию -> имя.
   - Бейдж навыка стрельбы с цветовой градацией и иконка/название основного оружия (`DrawPrimaryWeaponBadge`) или метка `Unarmed` / `OtherTower`.
5. **`Source/ControlledFarming.cs` (`FarmingMapComponent`):**
   - `MapComponentDraw()` переведён на zero-alloc цикл `for` вместо `.OfType<Zone_Greenhouse>()`.
   - `MapComponentTick()` использует кэшированный `cachedLightDef` (`TMM_GreenhouseLight`), переиспользуемый `zoneBuf` перед `Synchronize()`/`SyncPowerAndLights()`, и обратный цикл `for` при удалении осиротевших `Building_GreenhouseNode`.
6. **`Source/ComplexReceptionUI.cs` (`ComplexReceptionUI`):**
   - Кэшированы `FieldInfo` (`cachedFields`), `MethodInfo` (`getNextVisitMethod`, `hospitalIsOpenMethod`, `freeMedicalBedsMethod`), `PropertyInfo` (`fireTickProp`), массив аргумента `factionArg[1]`.
   - Результат следующего визита гостей в `GuestOptions` кэшируется на `(map, 60 тиков)`.
7. **`Source/Company.cs` (`CompanyLedger.GameComponentTick`) & `Source/Restaurant.cs` (`Restaurant.ProcessOrders`):**
   - `CompanyLedger`: ранний выход при `wallets == null || wallets.Count == 0` и zero-alloc цикл `for` вместо LINQ `.Where(...)`.
   - `Restaurant`: проверка `if (orders.Count > 0)` перед `orders.ToArray()`.
8. **Локализация (`Languages/English/Keyed/UiPolish.xml`, `Languages/Russian/Keyed/UiPolish.xml`):**
   - Добавлены 9 парных ключей (`TMM.UiPolish.RecruitReset`, `GuestNeedsSummary`, `GuestNeedsProblemsOnly`, `GuestNeedsNoProblems`, `OutpostLevelBar`, `OutpostStaffBar`, `WatchtowerShoot`, `WatchtowerUnarmed`, `WatchtowerOtherTower`).

## Доказательства на едином `SHA-256` `ac9b70946d7ce64f9ebe14c5578b265b719403e3321fa7b057aeaddfeec2e3e7`

- `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`: `checked 3086 references, missing 0`.
- `UiPolish.xml`: `EN_KEYS=41 RU_KEYS=41 DIFF=0`.
- `git diff --check HEAD`: `0`.
- Изменений схемы `Scribe` и новых производственных патчей `Harmony` нет.
- Все 9 затронутых живых наборов пройдены на одном `SHA-256` (`ac9b70946d7ce64f9ebe14c5578b265b719403e3321fa7b057aeaddfeec2e3e7`) с `runtimeErrors=0`, `gpuLost=false` (и `unresolvedReferences=0` там, где проверяется):
  - `TestRuns/LiveRecruitmentTerminal` (`fresh` 6/6 + `reload` 3/3 = 9/9)
  - `TestRuns/OutpostTab-FullSet-20261227-205603` (`38/38`)
  - `TestRuns/Farming-FullSet-20261227-205746` (`124/124`)
  - `TestRuns/Outdoor-FullSet-20261227-211418` (`27/27`; первый прогон `205936` дал единичный флейк `Native guest think tree did not issue outdoor job` при уже прошедшем `OutdoorUiProbe.json`, повторный прогон прошёл полностью)
  - `TestRuns/ServiceReadiness-FullSet-20261227-210048` (`38/38`)
  - `TestRuns/Restaurant-FullSet-20261227-210228` (`36/36`)
  - `TestRuns/Company-FullSet-20261227-210414` (`100/100`)
  - `TestRuns/LiveGarrisonUx-20261227-210552-676` (`28/28`, `unresolvedReferences=0`)
  - `TestRuns/LiveSaveFixtures-20261227-210650` (`4/4`: `Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`, `unresolvedReferences=0`)
- `Assemblies/TurboMegaMod.TestProbe.dll` отсутствует, процессов `RimWorld` нет.

## Особо проверить при аудите

- Баланс IMGUI (`BeginScrollView`/`EndScrollView`, `BeginGroup`/`EndGroup`, `GUI.color`, `Text.Font`, `Text.Anchor`) во всех 4 обновлённых диалогах.
- Корректность инвалидации кэшей на паузе (`forcePause = true`) при кликах пользователя (`Refresh`, `Problems only`, `Assign`, `SetShiftForTower`, смена специализации, поиск/найм).
- Отсутствие регрессий при смене карты или null-значениях (`producedThingDef`, `XenotypeIcon`, `passionMinorTex`, `Primary` оружие, `Find.TickManager`).
- `FarmingMapComponent`: безопасность перебора и удаления `Building_GreenhouseNode` в обратном цикле, отсутствие реентрантности `zoneBuf`.
- `ComplexReceptionUI`: корректность кэширования `FieldInfo`/`MethodInfo`/`PropertyInfo` и отсутствие гонки с `factionArg` в UI-потоке.

## Разрешённые пути записи

- `Tools/Build/CodexV024OptimizationUxAudit/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexV024OptimizationUxAudit.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexV024OptimizationUxAudit/REPORT.md` (до ~60 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1`, EN/RU паритет и `git diff --check HEAD`.
3. Сводку проверки всех 7 пунктов и подтверждение результатов по 9 живым наборам.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
