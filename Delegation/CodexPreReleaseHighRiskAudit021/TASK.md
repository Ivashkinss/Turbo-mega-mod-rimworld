# CodexPreReleaseHighRiskAudit021

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexPreReleaseHighRiskAudit021.json`.

## Цель

Провести финальный независимый предрелизный аудит опасных зон для **v0.21** (изменения поверх `208266e`) и вынести однозначный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` со списком конкретных блокеров `файл:строка`).

## Что проверить

1. **Состояние рабочего дерева и чистый diff (поверх `208266e`):**
   - Проверь `git status --short` и `git diff` по всем изменённым и новым файлам v0.21:
     - `Source/WatchtowerGuard.cs`, `Source/Dialog_WatchtowerGuards.cs`, `Source/Watchtower.cs`, `Source/ColonyPatrol.cs`
     - `Source/WallSpotlight.cs`
     - Новые `Defs/` (`Apparel_OfficerGreatcoat.xml`, `Weapons_EliteArsenalThree.xml`, `Apparel_HeavyEodArmor.xml`, `Weapons_HeavySupportFour.xml`, `Buildings_MilitaryArmory.xml`, `WorkGivers_WatchtowerGuard.xml`, `Hediffs_WallSpotlight.xml`), русские `DefInjected/` и `Keyed/` (`Watchtower.xml`, `WallSpotlight.xml`), `Textures/` для #85/#86/#87
     - Отсутствие незакоммиченного мусора, отладочных хуков вне флагов командной строки, лишних `.dll` кроме `Assemblies/TurboMegaMod.dll`, и отсутствие `Assemblies/TurboMegaMod.TestProbe.dll`.
2. **Опасные зоны:**
   - `WatchtowerRoster` / `GuardDuty` / `JobDriver_WatchtowerGuard`: очистка `TMM_watchtowerGuards` при `Saving` / `PostLoadInit` / `FinalizeInit`, безопасность ссылок `Scribe_References` на `tower` и `shift.pawn`, совместимость старых сейвов, отсутствие конфликтов с `ColonyPatrolRoute` / `WorkGiver_ColonyPatrol`.
   - `CompWallSpotlight`: сериализация `mode` со значением по умолчанию `AlwaysOn`, пересчёт `PowerOutput`, `TMM_Hediff_SpotlightIlluminated` (корректная выдача/обновление/снятие без утечек на чужие или уничтоженные пешки), совместимость старых сейвов.
   - `Harmony`-патчи и отсутствие регрессий по `WorldPawns`, транспорту и караванам; XML/текстурная целостность #85/#86/#87.
3. **Сверка доказательств регрессии:**
   - Сверь `Tools/Build/Release021Regression/REPORT.md` с текущим SHA-256 `Assemblies/TurboMegaMod.dll`: все наборы (включая `WallSpotlight`, `WatchtowerGuard`, `LiveSaveFixtures` 4/4, `FactionApparel` 266/266, `Equipment` 65/65, `LiveMeliorStory` 2/2, `VehicleRaid`, `Company`, `WorkContract`, `FactionRansom`, `UniformsAndEmp`, `Watchtower`, `DefenseTurrets`, `PatrolShifts`, `PatrolThreats`, `BarracksRooms`, `BarracksRest`, `RecruitmentTerminal`, `RecruitmentShuttle`, `PrisonRestrictions`) подтверждены на **одном и том же** итоговом SHA-256 (`a62bc508af5016fe6b26271264612f3bbd26e42201db04977e0c1ac52e927ab7`).
   - Повторно запусти статическую проверку:
     `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`) и `git diff --check HEAD`.

## Разрешённые пути записи

- `Tools/Build/CodexPreReleaseHighRiskAudit021/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexPreReleaseHighRiskAudit021.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `About/`, `README.md`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit`, `git push` и запускать `publish_release_branch.ps1` — бамп версии до `0.21`, коммит и публикацию выполнит Antigravity / пользователь после вердикта `ПРИНЯТЬ`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexPreReleaseHighRiskAudit021/REPORT.md` (до ~60 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1`, статус `Assemblies/TurboMegaMod.TestProbe.dll` (`отсутствует`).
3. Подтверждение по `Tools/Build/Release021Regression/REPORT.md` (совпадение SHA-256, зелёные прогоны, 4 старых сейва и `LiveMeliorStory`).
4. При `ОТКЛОНИТЬ` — точный список находок с `файл:строка` и требуемым исправлением; при `ПРИНЯТЬ` — краткая сводка проверенных опасных зон и остаточных оговорок (если есть).
