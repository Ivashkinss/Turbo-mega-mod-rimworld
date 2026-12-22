# Codex_RoomCategorizedFurniturePack

kind: implement · assignee: codex
afterTask: Codex_WowStyleEquipmentUiAndCraftableGear

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/Codex_RoomCategorizedFurniturePack.json`.
Запуск только после `Tools/Build/CodexWorkerState/Codex_WowStyleEquipmentUiAndCraftableGear.json` == `done`.

## Цель

Добавить большой набор **косметической и функциональной мебели**, аккуратно сгруппированной в подкатегории по комнатам: например, **«Казарма»**, **«Гостиная»**, **«Спальня»** (и при необходимости дополнительные комнатные группы вроде «Столовая»/«Кабинет»).

## Что нужно сделать

1. Проинспектируй существующие определения мебели (`Defs/ThingDefs_Buildings/Buildings_BarracksFurniture.xml`, `Buildings_OfficerFurniture.xml`, категории строительства `DesignationCategoryDef` / `DesignatorDropdownGroupDef` в игре и моде).
2. Организуй чистые подкатегории/группы строительства по комнатам (например, через отдельные подкатегории/выпадающие группы `DesignatorDropdownGroupDef` или удобную вкладку/разделение в Архитекторе), чтобы мебель раскладывалась чётко по комнатам:
   - **Казарма** (функциональная и косметическая мебель для бойцов/гарнизона);
   - **Гостиная** (диваны, журнальные столики, ковры, декоративные полки, лампы/торшеры и т.п. для уюта/красоты/отдыха);
   - **Спальня** (тумбочки, шкафы, комоды, прикроватный декор, картины/зеркала, светильники и т.п.);
   - при желании — дополнительные комнатные группы (например, Кабинет / Столовая) с единой аккуратной логикой.
3. Создай сбалансированные по стоимости/красоте/комфорту/функционалу `ThingDef` и чёткие PNG-текстуры без заглушек (часть с реальными геймплейными эффектами: комфорт, отдых, красота, прикроватные бонусы `CompFacility`, хранение или рекреация; часть — косметические детали интерьера).
4. Обеспечь полную EN/RU локализацию с паритетом ключей (`DIFF=0`).
5. Напиши живую пробу в `Tests/` + `Tools/`, проверяющую:
   - загрузку всех новых `ThingDef` и их группировок/подкатегорий без ошибок;
   - спавн и графическую инициализацию каждого нового предмета мебели на карте без пустых текстур и `runtimeErrors`;
   - сохранение/загрузку `Scribe` со спавненной мебелью.
6. На единой `Assemblies/TurboMegaMod.dll` прогони:
   - `.\Tools\build_assembly.ps1`, `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`), EN/RU parity (`DIFF=0`), `git diff --check HEAD` (`0`);
   - целевой живой тест мебели + `.\Tools\test_live_save_fixtures.ps1` (`4/4`).

## Разрешённые пути записи

- `Source/`, `Defs/`, `Languages/`, `Patches/`, `Textures/`, `Tests/`, `Tools/`, `Assemblies/TurboMegaMod.dll`
- `Tools/Build/Codex_RoomCategorizedFurniturePack/REPORT.md`
- `Tools/Build/CodexWorkerState/Codex_RoomCategorizedFurniturePack.json`

## Жёсткие запреты

- Запрещено редактировать `Delegation/QUEUE.json`, делать `git commit` и `git push`.
- Запрещено менять пользовательские сохранения и настройки.
- После прогонов не оставляй `Assemblies/TurboMegaMod.TestProbe.dll` и запущенный процесс `RimWorld`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Обязательные ворота и отчёт (`REPORT.md`, до ~60 строк)

- Единый `SHA-256` итоговой `Assemblies/TurboMegaMod.dll`, `missing 0`, `DIFF=0`, `git diff --check HEAD` чисто, `runtimeErrors=0`, `unresolvedReferences=0`, `gpuLost=false`.
- В `Tools/Build/Codex_RoomCategorizedFurniturePack/REPORT.md`: статус, перечень добавленной мебели и подкатегорий комнат, `SHA-256`, `TestRuns/`, «Куда смотреть Orchestrator» (`файл:строка`), что не проверено.
