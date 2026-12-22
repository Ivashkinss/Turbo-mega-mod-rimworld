# CodexGarrisonUxAudit

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexGarrisonUxAudit.json`.

## Цель

Провести независимый аудит 1-го этапа **v0.22** («Пульт гарнизона и обороны», массовое управление прожекторами и сменами, 3 кликабельных алерта и снятие устаревшего `TODO art`) поверх `53b23d5` и вынести однозначный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что проверить

1. **Состояние рабочего дерева и чистый diff (поверх `53b23d5`):**
   - `Source/Dialog_GarrisonConsole.cs`, `Source/ColonyAlerts.cs`
   - `Source/WallSpotlight.cs`, `Source/Watchtower.cs`, `Source/WatchtowerGuard.cs`, `Source/Dialog_WatchtowerGuards.cs`, `Source/ColonyPatrol.cs`, `Source/ColonyPatrolUI.cs`, `Source/FactionRansom.cs`
   - `Languages/English/Keyed/GarrisonUx.xml`, `Languages/Russian/Keyed/GarrisonUx.xml` (полный паритет ключей EN/RU)
   - `Defs/ThingDefs/Hero_SignatureGear.xml` (снят устаревший комментарий `TODO art`, по всей `Defs/` осталось `0` `TODO art`)
   - `Tests/InGameGarrisonUxProbe.cs`, `Tools/test_live_garrison_ux.ps1`
2. **Безопасность и отсутствие регрессий:**
   - Ноль изменений схемы `Scribe` и `Harmony`; полная совместимость со старыми сохранениями (`LiveSaveFixtures` 4/4).
   - Отсутствие утечек/лишних аллокаций и null-рисков в `Source/ColonyAlerts.cs` (`Alert_TmmPromotionReady`, `Alert_TmmRansomPaidPending`, `Alert_TmmUnmannedWatchtower`) при отсутствии карты/колонии/выкупленных/ролей.
   - Корректность и null-безопасность UI в `Source/Dialog_GarrisonConsole.cs` (смена/закрытие карты, пустые списки, снесённые вышки и прожекторы, `CameraJumper`, `CompWallSpotlight.CollectPlayerSpotlights` и `SetModeForAllOnMap`, сохранение совместимости гизмо `TMM_WallSpotlight`).
3. **Сверка доказательств и статики на едином SHA `f3a5fb0c7a4fb39b7ef5fa1459a1cfdb9f6041a4460a03d98cec61ab612f59bd`:**
   - Сверь `SHA-256` `Assemblies/TurboMegaMod.dll` (`f3a5fb0c7a4fb39b7ef5fa1459a1cfdb9f6041a4460a03d98cec61ab612f59bd`) с результатами в:
     - `TestRuns/LiveGarrisonUx-20261212-203452-348/Summary.json` (`21/21`)
     - `TestRuns/LiveWallSpotlight-20261212-203603-387/Summary.json` (`27 + 7`)
     - `TestRuns/LiveWatchtowerGuard-20261212-203957-301/Summary.json` (`11 + 6`)
     - `TestRuns/LivePatrolShiftsSummary.json` (`11 + 4`)
     - `TestRuns/LiveSaveFixtures-20261212-204339/Summary.json` (`4/4`)
   - Проверь `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`), `git diff --check HEAD` (`0`), отсутствие `Assemblies/TurboMegaMod.TestProbe.dll` и процессов `RimWorld`.

## Разрешённые пути записи

- `Tools/Build/CodexGarrisonUxAudit/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexGarrisonUxAudit.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexGarrisonUxAudit/REPORT.md` (до ~50 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1` и `git diff --check HEAD`.
3. Сводку проверенных файлов/рисков и сверку всех 5 прогонов с единым `SHA-256`.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
