# CodexGarrisonUxAuditR2

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexGarrisonUxAuditR2.json`.

## Цель

Проверить исправление обоих блокеров из `Tools/Build/CodexGarrisonUxAudit/REPORT.md`, а также добавленный экран и подсказки бонусов ролей/званий (`Dialog_ColonyRanks` / `ColonyRankFormatting`) поверх `53b23d5`, и вынести однозначный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что проверить

1. **Исправление обоих блокеров из R1:**
   - **Формат уведомления массовой смены:** `Languages/English/Keyed/GarrisonUx.xml` и `Languages/Russian/Keyed/GarrisonUx.xml` (`TMM.Garrison.ShiftAllApplied` использует `{0}` и `{1}` без двоеточия), `Source/Dialog_GarrisonConsole.cs` (`FormatShiftWindow`, `FormatShiftAppliedMessage`, пресет `0–24` выводит круглосуточную смену), `Source/Dialog_WatchtowerGuards.cs`. Реальный обработчик пресета проверен в `Tests/InGameGarrisonUxProbe.cs` (`ShiftAppliedMessageFormatsCleanlyViaPreset`).
   - **Zero-allocation проверка готовности к повышению:** `Source/ColonyPromotion.cs` (`MeetsRequirements` + `Ready` без создания `List<string>` / массивов / строк, идентичные пороги с `MissingFor`), граничное равенство `Ready == (MissingFor == null)` проверено на границе навыка и рекорда (`PromotionReadyAndMissingBoundaryParity`).
2. **Новый UX бонусов ролей и званий:**
   - `Source/Dialog_ColonyRanks.cs` (`ColonyRankFormatting`, `Dialog_ColonyRanks` — конкретные статы, настроение, радиус и бонусы ауры командира, требования и прогресс для выбранной пешки, защита от null/отсутствия роли).
   - `Source/ColonyRoles.cs` (`ColonyRoleGizmo.Make`, `AssignRoleWithUniformDialog`), `Source/ColonyPromotion.cs` (`PromoteGizmo`), `Source/Dialog_GarrisonConsole.cs` (кнопка перехода в справочник званий).
   - Полный паритет 56 ключей EN/RU в `Languages/{English,Russian}/Keyed/GarrisonUx.xml`, отсутствие изменений схемы `Scribe` и производственных патчей `Harmony`.
3. **Сверка доказательств и статики на едином SHA `b3f7d537e1cccb7d273baa0db984e88be33440b21b6a0215572d35289a6fbb3a`:**
   - Все 6 живых наборов на одном и том же `SHA-256` (`b3f7d537e1cccb7d273baa0db984e88be33440b21b6a0215572d35289a6fbb3a`):
     - `TestRuns/LiveGarrisonUx-20261212-213856-127/Summary.json` (`26/26`)
     - `TestRuns/ColonyRoles-FullSet-20261212-214002/Result.json` (`46/46`)
     - `TestRuns/ColonyRanks-FullSet-20261212-214137/Result.json` (`passed=true`)
     - `TestRuns/LiveWallSpotlight-20261212-214312-362/Summary.json` (`27 + 7`)
     - `TestRuns/LiveWatchtowerGuard-20261212-214525-359/Summary.json` (`11 + 6`)
     - `TestRuns/LiveSaveFixtures-20261212-214717/Summary.json` (`4/4`: `Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`)
   - Проверь `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`), `git diff --check HEAD` (`0`), `0` `TODO art` в `Defs/`, отсутствие `Assemblies/TurboMegaMod.TestProbe.dll` и процессов `RimWorld`.

## Разрешённые пути записи

- `Tools/Build/CodexGarrisonUxAuditR2/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexGarrisonUxAuditR2.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexGarrisonUxAuditR2/REPORT.md` (до ~50 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1` и `git diff --check HEAD`.
3. Сводку по обоим исправлениям R1, новым окнам/подсказкам бонусов званий и всем 6 прогонам с единым `SHA-256`.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
