# Codex_NuclearReactorAndUpgradeQuests

kind: implement · assignee: codex
afterTask: Codex_ConvertLetterQuestsToQuestsTab

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/Codex_NuclearReactorAndUpgradeQuests.json`.
Запуск только после `Tools/Build/CodexWorkerState/Codex_ConvertLetterQuestsToQuestsTab.json` == `done`.

## Цель

Добавить уникальную постройку **Ядерный реактор** и интересную многоэтапную цепочку квестов (в разделе **«Задания» / `Quests`**) по его улучшению:
- построить можно **только в единственном экземпляре**;
- базовая выработка при постройке равна **3 геотермальным генераторам (`10800 W`)**;
- после прохождения всей цепочки квестов улучшения выработка достигает **10 геотермальных генераторов (`36000 W`)**.

## Что нужно сделать

1. Проинспектируй существующие энергогенераторы, `PlaceWorker` и инфраструктуру квестов из `Codex_ConvertLetterQuestsToQuestsTab`.
2. Реализуй **Ядерный реактор**:
   - `ThingDef` + исследование в ветке технологий мода (`ResearchTab_Wasteland` / `ResearchProjectDefs/`) + собственная чёткая PNG-текстура и иконка;
   - строгая уникальность: `PlaceWorker` и проверка на постройку/фрейм/чертёж не позволяют разместить или построить второй экземпляр, пока существует один (с понятным сообщением игроку);
   - базовый выход энергии при постройке: `10800 W` (ровно `3 * 3600 W`, как 3 геотермальных генератора), с понятной индикацией текущего уровня и мощности в окне инспектора;
   - `Scribe`-безопасное хранение уровня модернизации реактора и прогресса цепочки квестов.
3. Реализуй интересную многоэтапную цепочку квестов улучшения реактора в штатной вкладке **«Задания» (`Quests`)** (например, 3–4 логических этапа улучшения/сбора редких компонентов/поставки стержней/стабилизации контура — так чтобы каждый пройденный этап ощутимо поднимал мощность реактора, а завершение всей цепочки давало ровно `36000 W` = `10 * 3600 W`).
4. Добавь полную EN/RU локализацию (`DIFF=0`).
5. Напиши живой тест в `Tests/` + `Tools/` и прогони на единой `Assemblies/TurboMegaMod.dll`:
   - проверка запрета размещения второго реактора (чертёж/постройка);
   - проверка базовой генерации `10800 W`;
   - появление квестов цепочки в `Find.QuestManager.QuestsListForReading`, прохождение этапов и достижение ровно `36000 W`;
   - сохранение/загрузка `Scribe` (уровень и мощность сохраняются);
   - `.\Tools\build_assembly.ps1`, `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`), EN/RU parity (`DIFF=0`), `.\Tools\test_live_save_fixtures.ps1` (`4/4`).

## Разрешённые пути записи

- `Source/`, `Defs/`, `Languages/`, `Patches/`, `Textures/`, `Tests/`, `Tools/`, `Assemblies/TurboMegaMod.dll`
- `Tools/Build/Codex_NuclearReactorAndUpgradeQuests/REPORT.md`
- `Tools/Build/CodexWorkerState/Codex_NuclearReactorAndUpgradeQuests.json`

## Жёсткие запреты

- Запрещено редактировать `Delegation/QUEUE.json`, делать `git commit` и `git push`.
- Запрещено менять пользовательские сохранения и настройки.
- После прогонов не оставляй `Assemblies/TurboMegaMod.TestProbe.dll` и запущенный процесс `RimWorld`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Обязательные ворота и отчёт (`REPORT.md`, до ~60 строк)

- Единый `SHA-256` итоговой `Assemblies/TurboMegaMod.dll`, `missing 0`, `DIFF=0`, `git diff --check HEAD` чисто, `runtimeErrors=0`, `unresolvedReferences=0`, `gpuLost=false`.
- В `Tools/Build/Codex_NuclearReactorAndUpgradeQuests/REPORT.md`: статус, детали квестовой цепочки и этапов мощности, файлы, `SHA-256`, `TestRuns/`, «Куда смотреть Orchestrator» (`файл:строка`), что не проверено.
