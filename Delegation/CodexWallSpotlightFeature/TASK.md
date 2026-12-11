# CodexWallSpotlightFeature

kind: implement · assignee: codex · afterTask: CodexFixPlaytestAuditTail

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexWallSpotlightFeature.json`.

## Цель

Реализовать настенный охранный прожектор (`TMM_WallSpotlight`, «Настенный прожектор») по п. 7 из `Delegation/FEATURE-ROADMAP-2026-11-28.md` в едином стиле с существующими настенными турелями (`Source/DefenseTurrets.cs` и `Defs/ThingDefs_Buildings/Buildings_DefenseTurrets.xml`).

## Функциональные требования

1. **Настенное размещение и жизненный цикл (`Source/WallSpotlight.cs` + `PlaceWorker`):**
   - Используй проверенный в `Source/DefenseTurrets.cs` паттерн крепления к стене (`N/E/S/W` грань существующей стены без занятия отдельной напольной клетки под постройку), отклоняй размещение вне стены и корректно сноси/убирай прожектор без ошибок, если опорная стена уничтожена или снесена.
2. **Питание и направленное освещение:**
   - Потребление порядка `100–120 W` (`CompPowerTrader`), выключатель (`CompFlickable`), подсветка (`CompGlower`) и/или чистая проекция зоны освещения перед прожектором, когда он запитан и включён.
   - Перед любым Harmony-патчем проверь через `Tools/` / reference-сборки фактические сигнатуры RimWorld 1.7 (`GlowGrid`, `StatPart_Glow`, `ShotReport`). Предпочитай максимально чистую и сохраняемую схему: например, проекция реального света перед стеной (при питании) так, чтобы защитники и турели в зоне прожектора / по освещённым целям не получали ночной штраф темноты, с чистой отвязкой при выключении, обесточивании, сносе стены и сохранении/загрузке (`Scribe`).
3. **Текстуры и Def-ы:**
   - Создай аккуратные непустые PNG-спрайты `256×256` с прозрачным фоном в `Textures/Things/Building/Security/` (направления `Graphic_Multi` `North/East/South/West` + иконка интерфейса для `TMM_WallSpotlight`), чтобы в логах игры не было ни одной отсутствующей текстуры.
4. **Локализация:**
   - Полные английские `label`/`description` (и любые UI-строки) в Def XML / `Languages/English/Keyed/` и полные русские переводы в `Languages/Russian/DefInjected/...` и `Languages/Russian/Keyed/`. Обязателен зелёный прогон `test_ingame_localization.ps1` с 0 ошибок.
5. **Живая проба и скрипт:**
   - Напиши `Tests/InGameWallSpotlightProbe.cs` и `Tools/test_live_wall_spotlight.ps1` (**сохрани `.ps1` в UTF-8 с BOM**, если в нём есть кириллица!).
   - Проверь в игре:
     - валидность размещения на стене во всех 4 поворотах и отказ на пустой клетке без стены;
     - включение питания повышает освещённость в зоне перед стеной;
     - при выключении тумблером или обесточивании прожектор гаснет;
     - разрушение опорной стены безопасно убирает прожектор без исключений;
     - корректное save/load (состояние включённости/питания и света восстанавливается) при `runtimeErrors = 0`, `unresolvedReferences = 0`, `gpuLost = false`.

## Разрешённые пути записи

- `Source/WallSpotlight.cs`
- `Defs/ThingDefs_Buildings/Buildings_DefenseTurrets.xml` или `Defs/ThingDefs_Buildings/Buildings_WallSpotlight.xml`
- `Textures/Things/Building/Security/TMM_WallSpotlight*.png`
- `Languages/English/**`, `Languages/Russian/**`
- `Tests/InGameWallSpotlightProbe.cs`, `Tools/test_live_wall_spotlight.ps1`
- `Assemblies/TurboMegaMod.dll` (только через `.\Tools\build_assembly.ps1`)
- `Tools/Build/CodexWallSpotlightFeature/REPORT.md`, `Tools/Build/CodexWorkerState/CodexWallSpotlightFeature.json`, изолированные `TestRuns/`

## Жёсткие запреты и правила

- Не редактируй `Delegation/QUEUE.json`, не делай `git commit` и `git push`, не трогай `StrategicOutpost*`, пользовательские сейвы и настройки.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.
- Перед любым запуском RimWorld проверь `Get-Process RimWorld*` (если игра пользователя запущена — ACK `state: "error"`, чужой процесс не убивай). Закрывай только свой процесс, удаляй `Assemblies/TurboMegaMod.TestProbe.dll`.
- При неразрешимом сбое ставь ACK `state: "error"`, чтобы цепочка `afterTask` остановилась.

## Обязательные команды проверки

1. `.\Tools\build_assembly.ps1`
2. `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`)
3. `.\Tools\test_ingame_localization.ps1` (`0 errors`)
4. `.\Tools\test_live_wall_spotlight.ps1`
5. `.\Tools\test_live_defense_turrets.ps1` (регрессия общей настенной механики турелей)

В `Tools/Build/CodexWallSpotlightFeature/REPORT.md` (до ~60 строк) укажи: вердикт, изменённые/добавленные файлы, команды и exit code, пути `TestRuns/`, ключевые поля (`passed`, `checks`, `runtimeErrors`, `unresolvedReferences`, `gpuLost`, единый `SHA256`) и отсутствие `Assemblies/TurboMegaMod.TestProbe.dll`.
