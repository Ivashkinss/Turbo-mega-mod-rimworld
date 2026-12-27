# CodexV023OptimizationUxAudit

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexV023OptimizationUxAudit.json`.

## Цель

Провести независимый аудит этапа **v0.23 Stage 1 (оптимизация и визуальное/UX-улучшение существующих окон)** поверх `d243cc0` и вынести однозначный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что изменено

1. **Оптимизация производительности и холостых тиков:**
   - `Source/GearCraftUtility.cs` (`BuildInStockSet`, `BuildCraftableNowSet`) и `Source/MainTabWindow_GearReference.cs`: однопроходная фильтрация по наличию и доступному крафту вместо сканирования карты на каждой строке.
   - `Source/MainTabWindow_FactionHierarchy.cs`: статический кэш `HeroDef` по `factionDef` (вместо сканирования и сортировки `AllDefs` на каждом кадре).
   - `Source/Watchtower.cs`, `Source/SupernaturalGenes.cs`: кэширование `HediffDef` в периодических тиках.
   - `Source/GuestAddictionSupply.cs`, `Source/GuestGeneticSupply.cs`, `Source/GuestHemogen.cs`, `Source/GuestOutdoor.cs`, `Source/HotelBilling.cs`: защита `retry.Count > 0` в холостых тиках и `HashSet<Pawn>` в `ProcessPayments()` вместо `O(N²)`.
   - Кэширование UI-данных в `Dialog_UniformLoadout.cs`, `Dialog_UniformGearPicker.cs`, `MainTabWindow_Chronicle.cs`, `GuestDossierDialog.cs`, `ComplexServicesDialog.cs`.
2. **Визуальные и UX-улучшения:**
   - `Source/EquipmentPaperDoll.cs`, `Source/EquipmentSlots.cs`, `Source/Dialog_UniformLoadout.cs`: цветные индикаторы заполненных/пустых слоёв торса с подробными тултипами, заголовки секций, подсветка наведения.
   - `Source/Dialog_UniformGearPicker.cs`: фильтры `Все / На складе / Крафт`, зелёные бейджи `×N`, подсказка в поиске, двойной клик для быстрого применения.
   - `Source/MainTabWindow_Chronicle.cs`: кэш, плашка акта и прогресс-бар голодисков, прогресс-бары фракционных веток, 4 вкладки фильтров (`Всё / Активные / Фракции / История`), кнопки «Задания» и «Обновить» (сигнатура `BuildLines(SparkStory)` сохранена).
   - `Source/ServiceReadiness.cs`, `Source/ComplexServicesDialog.cs`, `Source/GuestDossierDialog.cs`: счётчик замечаний и кнопки быстрого перехода к нужным разделам (`OpenServicesPage`), живая строка статуса служб, динамическая высота прокрутки (вместо фиксированных `2350`), полосатые строки и цветовая маркировка VIP/Постоянных/Чёрного списка в досье.
   - `Languages/{English,Russian}/Keyed/UiPolish.xml`: 29/29 ключей (`DIFF=0`).
3. **Найденный и исправленный баг + обновление тестов:**
   - `Source/ComplexManagement.cs:146–153`: в `Building_ComplexDesk.Employee` добавлена проверка `pawn == null`, `employees == null` и `e != null` (устраняет реальный `NullReferenceException`, выявленный прогоном `ServiceReadiness`).
   - `Tests/InGameServiceReadinessProbe.cs:81–83`: обновлена устаревшая проверка времён v0.19 под актуальное правило v0.20 в `CompanyRules.Participates` (участие через обычный приоритет работы вместо удалённого флага `employee.company`).
   - `Tests/InGameGearUxProbe.cs`: добавлены проверки `GearCraftSetsMatchScalarHelpers`, `PickerAvailabilityFiltersWork`, `ChronicleTabOpenedAndRendered`.

## Доказательства на едином `SHA-256` `01f06c3aef3dba600ee880577ed83ece59aced362067e07a0e1b4194e7fcf8f3`

- `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`: `checked 3080 references, missing 0`.
- `UiPolish.xml`: `EN=29 RU=29 DIFF=0`.
- `git diff --check HEAD`: `0`.
- Изменений схемы `Scribe` и новых производственных патчей `Harmony` нет.
- Все 8 живых наборов пройдены на одном `SHA-256` (`01f06c3aef3dba600ee880577ed83ece59aced362067e07a0e1b4194e7fcf8f3`) с `runtimeErrors=0`, `unresolvedReferences=0`, `gpuLost=false`:
  - `TestRuns/LiveGearUx-20261227-003353-047/Summary.json` (`29/29`)
  - `TestRuns/Equipment-FullSet-20261227-003445/Result.json` (`66/66`)
  - `TestRuns/ColonyRoles-FullSet-20261227-003811/Result.json` (`46/46`)
  - `TestRuns/StoryEngine-FullSet-20261227-003944/Result.json` (`54/54`)
  - `TestRuns/ServiceReadiness-FullSet-20261227-004207/Result.json` (`35/35`)
  - `TestRuns/Dossier-FullSet-20261227-004340/Result.json` (`30/30`)
  - `TestRuns/LiveGarrisonUx-20261227-004511-567/Summary.json` (`28/28`)
  - `TestRuns/LiveSaveFixtures-20261227-004602/Summary.json` (`4/4`: `Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`)

## Разрешённые пути записи

- `Tools/Build/CodexV023OptimizationUxAudit/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexV023OptimizationUxAudit.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexV023OptimizationUxAudit/REPORT.md` (до ~50 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1` и `git diff --check HEAD`.
3. Сводку проверки оптимизаций, UI-доработок, фикса `ComplexManagement.cs:148` и всех 8 прогонов на едином `SHA-256`.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
