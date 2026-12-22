# Codex_ConvertLetterQuestsToQuestsTab

kind: implement · assignee: codex
afterTask: Codex_BuildingClimatePanel

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/Codex_ConvertLetterQuestsToQuestsTab.json`.
Запуск только после `Tools/Build/CodexWorkerState/Codex_BuildingClimatePanel.json` == `done`.

## Цель

Провести ревизию всех квестов и квестоподобных поручений нашего мода, которые сейчас приходят игроку просто письмами, и перевести их в полноценный раздел RimWorld **«Задания» (`Quests`)**.

## Что нужно сделать

1. Проведи полный аудит мест отправки квестов/поручений через письма:
   - `Source/StoryLetter.cs`, `Source/SparkStory.cs`, `Source/StoryDefs.cs`, `Source/StoryStage_*.cs`, `Defs/StoryDefs/`
   - `Source/ComplexRecruitQuest.cs`
   - `Source/FactionEvents_A.cs`, `Source/FactionEvents_B.cs`
   - `Defs/QuestScriptDefs/`, `Source/QuestNode_*.cs`, `Source/QuestPart_*.cs` (и прочие модули мода, где игроку выдаются задания/этапы).
2. Реализуй единый, чистый и безопасный мост/генерацию настоящих `RimWorld.Quest` (с `QuestPart`, заголовком, описанием, текущей целью/статусом, принятием/выполнением/провалом и привязкой письма-уведомления к конкретному `Quest`, чтобы клик/уведомление вело в раздел «Задания»):
   - все вновь запускаемые квесты мода, ранее жившие только в письмах, должны отображаться в штатной вкладке «Задания» (`Find.QuestManager.QuestsListForReading`);
   - обеспечь полную обратную совместимость `Scribe` со старыми сохранениями (`Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`) и при необходимости безопасную синхронизацию/миграцию уже активных сюжетных/наймовых цепочек без потери прогресса и без ошибок загрузки.
3. Добавь полную локализацию EN/RU (`DIFF=0`) и опиши в `REPORT.md` полный перечень переведённых в «Задания» квестов/событий.
4. Проверь на одной финальной `Assemblies/TurboMegaMod.dll`:
   - `.\Tools\build_assembly.ps1`, `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`), EN/RU parity (`DIFF=0`), `git diff --check HEAD` (`0`);
   - живая проба в `Tests/` + `Tools/`, подтверждающая появление переведённых квестов в `Find.QuestManager.QuestsListForReading` и переход их состояний (активно -> выполнено / провалено) + регрессия затронутых компонентов (сюжет/наём/фракции) + `.\Tools\test_live_save_fixtures.ps1` (`4/4`).

## Разрешённые пути записи

- `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Tools/`, `Assemblies/TurboMegaMod.dll`
- `Tools/Build/Codex_ConvertLetterQuestsToQuestsTab/REPORT.md`
- `Tools/Build/CodexWorkerState/Codex_ConvertLetterQuestsToQuestsTab.json`

## Жёсткие запреты

- Запрещено редактировать `Delegation/QUEUE.json`, делать `git commit` и `git push`.
- Запрещено менять пользовательские сохранения и настройки.
- После прогонов не оставляй `Assemblies/TurboMegaMod.TestProbe.dll` и запущенный процесс `RimWorld`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Обязательные ворота и отчёт (`REPORT.md`, до ~60 строк)

- Единый `SHA-256` итоговой `Assemblies/TurboMegaMod.dll`, `missing 0`, `DIFF=0`, `git diff --check HEAD` чисто, `runtimeErrors=0`, `unresolvedReferences=0`, `gpuLost=false`.
- В `Tools/Build/Codex_ConvertLetterQuestsToQuestsTab/REPORT.md`: статус, список перенесённых в «Задания» квестов, изменённые файлы, `SHA-256`, `TestRuns/`, «Куда смотреть Orchestrator» (`файл:строка`), что не проверено.
