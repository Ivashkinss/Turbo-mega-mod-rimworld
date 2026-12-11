# CodexFullRegressionAndOldSaves020

kind: run · assignee: codex · afterTask: CodexModernGearIntegrationAndGearRefAudit

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexFullRegressionAndOldSaves020.json`.

## Цель

Провести полную регрессионную проверку и проверку совместимости со старыми сохранениями для кандидата релиза **v0.20** на **единой итоговой DLL** из предыдущего шага (`Assemblies/TurboMegaMod.dll`), без изменения исходников мода и дефов.

## Правила для режима `run`

- **Запрещено менять** `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/` и пересобирать `Assemblies/TurboMegaMod.dll`.
- Перед серией зафиксируй `SHA256` файла `Assemblies/TurboMegaMod.dll` и убедись после каждого шага, что он не менялся.
- Если какой-то набор тестов упал — не ослабляй проверки и не маскируй ошибку: дособери диагностику упавшего профиля (путь `TestRuns/...`, `Result.json`, ключевые строки `stdout`), укажи вероятный `файл:строка` причины и заверши задачу с ACK `state: "error"`, чтобы цепочка остановилась до приёмки.

## Обязательная матрица прогонов

1. **Статика и локализация:**
   - `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`)
   - `.\Tools\test_ingame_localization.ps1` (`0 errors`)
2. **Совместимость со старыми сохранениями (`Delegation/ReleaseFinalRegression/SAVE-FIXTURES.json`):**
   - `.\Tools\test_live_save_fixtures.ps1` (`Old017`, `Old017Vehicles`, `Melior`, `Autosave-2` — одежда Бети, `unresolvedReferences = 0`, `runtimeErrors = 0`, `gpuLost = false`)
   - `.\Tools\test_live_melior_story.ps1` (Нулевой синт и продолжающийся сюжет)
3. **Матрица фич и недавних правок (все на том же SHA-256):**
   - `.\Tools\test_component.ps1 -Component VehicleRaid -UseBuiltAssembly`
   - `.\Tools\test_company_reload.ps1`
   - `.\Tools\test_faction_ransom_reload.ps1`
   - `.\Tools\test_work_contract_reload.ps1`
   - `.\Tools\test_live_watchtower.ps1`
   - `.\Tools\test_live_wall_spotlight.ps1`
   - `.\Tools\test_live_defense_turrets.ps1`
   - `.\Tools\test_live_patrol_shifts.ps1`
   - `.\Tools\test_live_patrol_threats.ps1`
   - `.\Tools\test_live_barracks_rooms.ps1`
   - `.\Tools\test_live_barracks_rest.ps1`
   - `.\Tools\test_live_recruitment_terminal.ps1`
   - `.\Tools\test_live_recruitment_shuttle.ps1`
   - `.\Tools\test_live_prison_restrictions.ps1`
   - `.\Tools\test_live_uniforms_and_emp.ps1`
   - `.\Tools\test_component.ps1 -Component FactionApparel -UseBuiltAssembly`
   - `.\Tools\test_component.ps1 -Component Equipment -UseBuiltAssembly`

## Разрешённые пути записи

- `Tools/Build/CodexFullRegressionAndOldSaves020/REPORT.md` (и при желании `Tools/Build/CodexFullRegressionAndOldSaves020/MATRIX.json`)
- `Tools/Build/CodexWorkerState/CodexFullRegressionAndOldSaves020.json`
- Изолированные `TestRuns/`, а также стандартные `Documentation/*-Reload.json`, создаваемые самими тестовыми скриптами.

## Жёсткие запреты и правила

- Не редактируй `Delegation/QUEUE.json`, не делай `git commit` и `git push`, не трогай пользовательские сейвы и настройки.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.
- Перед каждым запуском RimWorld проверяй `Get-Process RimWorld*` (если запущена игра пользователя — ACK `state: "error"` «игра запущена», чужой процесс не убивай). После прогонов `Assemblies/TurboMegaMod.TestProbe.dll` должен отсутствовать.

## Формат отчёта

В `Tools/Build/CodexFullRegressionAndOldSaves020/REPORT.md` выведи единый `SHA256` DLL, итоговый статус (ALL PASS / FAIL), markdown-таблицу по каждому прогону (скрипт, exit code, путь `TestRuns/...`, `passed`/checks, `runtimeErrors`, `unresolvedReferences`, `gpuLost`) и подтверждение отсутствия `Assemblies/TurboMegaMod.TestProbe.dll`.
