# Codex_PromotionCeremonyArrivalFix

kind: implement · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/Codex_PromotionCeremonyArrivalFix.json`.

## Цель

Устранить баг церемонии повышения: при повышении повышаемый колонист не приходит к месту церемонии, а остаётся стоять там, где стоял, и просто поворачивается в сторону места повышения.

## Что нужно сделать

1. Проинспектируй логику церемонии повышения в `Source/ColonyPromotion.cs` (а также связанные `ColonyRoles.cs` / `Dialog_ColonyRanks.cs` и `Defs/` лорды/обязанности/работы, если используются).
2. Исправь поведение так, чтобы повышаемый колонист физически шёл к месту церемонии (целевой клетке у трибуны/места сбора/командира) перед началом или завершением повышения, с безопасным фоллбэком, если путь заблокирован или недостижим, без зависаний `Lord`/`Duty`, потери расписания или ошибок `Scribe`.
3. Добавь живую проверку (в `Tests/InGameColonyRolesProbe.cs` или отдельный сценарий пробы): помести повышаемого колониста на дистанцию от места церемонии, запусти повышение и докажи в реальной игре, что колонист физически переместился к точке церемонии перед завершением акта повышения.
4. Прогони на одной финальной сборке `Assemblies/TurboMegaMod.dll`:
   - `.\Tools\build_assembly.ps1`
   - `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`)
   - `.\Tools\test_component.ps1 -Component ColonyRoles -FullSet -UseBuiltAssembly -TimeoutSeconds 240`
   - `.\Tools\test_live_garrison_ux.ps1`
   - `.\Tools\test_live_save_fixtures.ps1` (`4/4`)

## Разрешённые пути записи

- `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Tools/`, `Assemblies/TurboMegaMod.dll`
- `Tools/Build/Codex_PromotionCeremonyArrivalFix/REPORT.md`
- `Tools/Build/CodexWorkerState/Codex_PromotionCeremonyArrivalFix.json`

## Жёсткие запреты

- Запрещено редактировать `Delegation/QUEUE.json`, делать `git commit` и `git push`.
- Запрещено менять пользовательские сохранения и настройки.
- После прогонов не оставляй `Assemblies/TurboMegaMod.TestProbe.dll` и запущенный процесс `RimWorld`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Обязательные ворота и отчёт (`REPORT.md`, до ~60 строк)

- Один общий `SHA-256` итоговой `Assemblies/TurboMegaMod.dll` во всех прогонах, `missing 0`, `git diff --check HEAD` чисто, паритет EN/RU (`DIFF=0`), `runtimeErrors=0`, `unresolvedReferences=0`, `gpuLost=false`.
- В `Tools/Build/Codex_PromotionCeremonyArrivalFix/REPORT.md` укажи: статус (`PASS`/`FAIL`), список изменённых файлов, итоговый `SHA-256`, `check_assembly_refs.ps1`, папки `TestRuns/` с результатами, «Куда смотреть Orchestrator» (`файл:строка`), что не проверено.
