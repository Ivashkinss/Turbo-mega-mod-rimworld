# Codex_WowStyleEquipmentUiAndCraftableGear

kind: implement · assignee: codex
afterTask: Codex_NuclearReactorAndUpgradeQuests

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/Codex_WowStyleEquipmentUiAndCraftableGear.json`.
Запуск только после `Tools/Build/CodexWorkerState/Codex_NuclearReactorAndUpgradeQuests.json` == `done`.

## Цель

1. Переработать окно снаряжения (как в редакторе комплекта `Dialog_UniformLoadout`, так и в стандартной вкладке снаряжения колониста `ITab_TMM_Equipment`) по удобному принципу **World of Warcraft**: наглядный силуэт/схема вокруг персонажа, сразу понятно куда и что надевается, плюс понятное отображение **слоёв RimWorld** (например, переключатель слоёв или несколько контуров/кругов слотов).
2. В редакторе снаряжения при выборе вещи на замену показывать **`+` / `-` по характеристикам** относительно текущей надетой вещи (с цветовой подсветкой улучшений и ухудшений).
3. Проверить все наши новые вещи мода (`Apparel` и `Weapon`) и гарантировать, что все крафтовые/массовые новинки имеют рецепты крафта и открываются по ветке технологий.

## Что нужно сделать

1. Проинспектируй `Source/EquipmentSlots.cs`, `Source/Dialog_UniformLoadout.cs`, `Source/EquipmentLoadoutStats.cs`, `Source/GearCraftUtility.cs`, а также все дефы нашей новой одежды/оружия (`Defs/ThingDefs/`, `Defs/RecipeDefs/`, `Defs/ResearchProjectDefs/`).
2. **WoW-макет в `ITab_TMM_Equipment` и `Dialog_UniformLoadout`:**
   - перестрой раскладку слотов по образцу WoW paperdoll (силуэт/портрет в центре, понятные зоны: голова/глаза, торс/слои, ноги, пояс, рюкзак, основное и запасное оружие);
   - добавь удобное представление слоёв RimWorld (переключатель режима/слоя или чёткие раздельные контуры слотов нательный / средний / верхний / силовая броня без каши и перекрытий);
   - **важно:** сохрани конструктор `internal Dialog_UniformLoadout(ColonyRoleDef, ColonyRank, ApparelPolicy, Pawn = null)` и публичную фабрику `Create(...)` для рефлексии в `Tests/InGameEquipmentProbe.cs`!
3. **`+`/`-` по характеристикам в выборе замены (`Dialog_UniformLoadout`):**
   - при выборе новой вещи (отдельное окно выбора или расширенный список выбора с превью статов) отображай конкретную разницу `+` / `-` к текущему предмету в слоте (защита острая/тупая/тепло, изоляция холод/тепло, скорость движения, скорость работы, грузоподъёмность, для оружия — урон/ДПС/дальность/перезарядка), зелёным/красным.
4. **Крафт и ветка технологий всех новых вещей:**
   - проведи полный аудит наших новых `ThingDef` (одежда, броня, рюкзаки, оружие) в `Defs/ThingDefs/`;
   - всем новым вещам без рецепта крафта (за исключением намеренно уникальных квестовых/геройских реликвий, если таковые помечены — их перечислить отдельно в `REPORT.md`) добавь рабочий `recipeMaker` / `RecipeDef` с привязкой к соответствующим исследованиям в нашей ветке технологий (`ResearchTab_Wasteland`).
5. Добавь EN/RU ключи (`DIFF=0`) и обнови/расширь проверки в `Tests/` (`InGameEquipmentProbe.cs`, `InGameGearUxProbe.cs`) для проверки нового UI выбора с `+`/`-`, переключения слоёв и крафтовости новых вещей.
6. На одной финальной `Assemblies/TurboMegaMod.dll` прогони:
   - `.\Tools\build_assembly.ps1`, `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`), EN/RU parity (`DIFF=0`), `git diff --check HEAD` (`0`);
   - `.\Tools\test_component.ps1 -Component Equipment -FullSet -UseBuiltAssembly -TimeoutSeconds 240`
   - `.\Tools\test_component.ps1 -Component ColonyRoles -FullSet -UseBuiltAssembly -TimeoutSeconds 240`
   - `.\Tools\test_live_gear_ux.ps1`
   - `.\Tools\test_live_save_fixtures.ps1` (`4/4`)

## Разрешённые пути записи

- `Source/`, `Defs/`, `Languages/`, `Patches/`, `Textures/`, `Tests/`, `Tools/`, `Assemblies/TurboMegaMod.dll`
- `Tools/Build/Codex_WowStyleEquipmentUiAndCraftableGear/REPORT.md`
- `Tools/Build/CodexWorkerState/Codex_WowStyleEquipmentUiAndCraftableGear.json`

## Жёсткие запреты

- Запрещено редактировать `Delegation/QUEUE.json`, делать `git commit` и `git push`.
- Запрещено менять пользовательские сохранения и настройки.
- После прогонов не оставляй `Assemblies/TurboMegaMod.TestProbe.dll` и запущенный процесс `RimWorld`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Обязательные ворота и отчёт (`REPORT.md`, до ~60 строк)

- Единый `SHA-256` итоговой `Assemblies/TurboMegaMod.dll`, `missing 0`, `DIFF=0`, `git diff --check HEAD` чисто, `runtimeErrors=0`, `unresolvedReferences=0`, `gpuLost=false`.
- В `Tools/Build/Codex_WowStyleEquipmentUiAndCraftableGear/REPORT.md`: статус, список добавленных рецептов/исследований, изменённые файлы, `SHA-256`, `TestRuns/`, «Куда смотреть Orchestrator» (`файл:строка`), что не проверено.
