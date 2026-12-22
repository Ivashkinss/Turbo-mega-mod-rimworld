# Codex_BuildingClimatePanel

kind: implement · assignee: codex
afterTask: Codex_PromotionCeremonyArrivalFix

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/Codex_BuildingClimatePanel.json`.
Запуск только после `Tools/Build/CodexWorkerState/Codex_PromotionCeremonyArrivalFix.json` == `done`.

## Цель

Добавить отдельную климатическую панель для обычных зданий — по аналогии с климатической панелью теплицы, но **без освещения** (только поддержание температуры помещения).

## Что нужно сделать

1. Проинспектируй `Source/ManualGreenhouse.cs`, `Source/FarmingPowerBudget.cs` и соответствующие дефы/текстуры/локализацию теплицы (`Defs/`, `Textures/`, `Languages/`).
2. Реализуй постройку (ThingDef + Comp/логика + чистая текстура/иконка PNG):
   - работает в любом закрытом помещении/здании (нагрев и охлаждение к заданной целевой температуре);
   - энергопотребление разумно масштабируется от площади комнаты и перепада внутренней/наружной температуры (через общую логику расчёта климата без дублирования кода);
   - **не имеет** встроенного освещения/фитолампы и не тратит энергию на свет;
   - открывается логичным исследованием (рядом с технологией климата теплицы или базовым электроклиматом), корректно сохраняется/загружается через `Scribe` без поломки старых сейвов.
3. Добавь полную локализацию EN/RU с нулевым диффом ключей (`DIFF=0`).
4. Напиши целевой живой тест в `Tests/` + скрипт запуска в `Tools/` и прогони на единой `Assemblies/TurboMegaMod.dll`:
   - спавн панели в закрытой комнате, обогрев в холод и охлаждение в жару, проверка отсутствия излучения света (`glowGrid` / отсутствие светового компа), масштабирование расхода энергии, сохранение/загрузка `Scribe`;
   - `.\Tools\build_assembly.ps1`, `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`), EN/RU parity (`DIFF=0`), `.\Tools\test_live_save_fixtures.ps1` (`4/4`).

## Разрешённые пути записи

- `Source/`, `Defs/`, `Languages/`, `Patches/`, `Textures/`, `Tests/`, `Tools/`, `Assemblies/TurboMegaMod.dll`
- `Tools/Build/Codex_BuildingClimatePanel/REPORT.md`
- `Tools/Build/CodexWorkerState/Codex_BuildingClimatePanel.json`

## Жёсткие запреты

- Запрещено редактировать `Delegation/QUEUE.json`, делать `git commit` и `git push`.
- Запрещено менять пользовательские сохранения и настройки.
- После прогонов не оставляй `Assemblies/TurboMegaMod.TestProbe.dll` и запущенный процесс `RimWorld`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Обязательные ворота и отчёт (`REPORT.md`, до ~60 строк)

- Единый `SHA-256` итоговой `Assemblies/TurboMegaMod.dll` во всех прогонах, `missing 0`, `git diff --check HEAD` чисто, `DIFF=0`, `runtimeErrors=0`, `unresolvedReferences=0`, `gpuLost=false`.
- В `Tools/Build/Codex_BuildingClimatePanel/REPORT.md`: статус (`PASS`/`FAIL`), изменённые/добавленные файлы, итоговый `SHA-256`, `check_assembly_refs.ps1`, папки `TestRuns/` с проверками, «Куда смотреть Orchestrator» (`файл:строка`), что не проверено.
