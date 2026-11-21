# NeonGeneIcons — свои значки 66 генов, способностей и ксенотипов (ответ Neon 58)

kind: integrate + run · assignee: gemini (Antigravity)

Ответ Neon: `Delegation/StoryContent/GeneIcons`. Промпт со списком: `Delegation/Hydrogen/58-Neon-GeneAbilityIcons-SVG-PROMPT.md`.

> **Обновление 22.11 (Claude).** 49 значков уже встроены Claude: PNG лежат в `Textures/UI/Icons/TMM/{Genes,Abilities,Xenotypes}/`, `iconPath` переведён во всех Genes_/Abilities_/Xenotype_ файлах. **Тебе осталось только 17 генов синтов** (PNG уже растрированы в `Textures/UI/Icons/TMM/Genes/`): TMM_Body_RobotChassis, TMM_Body_SynthGen1, TMM_Chassis_LogicCore, TMM_Chassis_NoApparel, TMM_Chassis_SteelArmor, TMM_Head_RobotChassis, TMM_Head_SynthGen1/2/3, TMM_Skin_FullColorChassis, TMM_Skin_SynthGen2, TMM_Synth_LightPlating, TMM_Synth_MechanicalArmor, TMM_Synth_NeuralComponent, TMM_Synth_NoFood, TMM_Synth_PolymerFace, TMM_Synth_UncannyMachine. Сделай это прямо в рамках NeonSynthModels: при встраивании генов синтов ставь `iconPath` `UI/Icons/TMM/Genes/<defName>`. Отдельный прогон не нужен.

## Сделать
1. SVG → PNG (`Tools/svg_to_png.ps1`): гены `Art/GeneIcons/<defName>.svg` → `Textures/UI/Icons/TMM/Genes/<defName>.png` (128 px); способности `Art/AbilityIcons` → `Textures/UI/Icons/TMM/Abilities/` (128); ксенотипы `Art/XenotypeIcons` → `Textures/UI/Icons/TMM/Xenotypes/` (128, белые — проверь, что непрозрачные пиксели белые).
2. В каждом def из таблицы промпта замени ванильный `iconPath` на свой: `UI/Icons/TMM/Genes/<defName>` и т. д. Гены синтов (из Neon 57) правь там, куда их положила задача NeonSynthModels; если она ещё не встроена — сделай эту задачу после неё.
3. Лист предпросмотра всех значков на тёмном фоне → `Tools/Build/GeminiNeonGeneIcons/icons_sheet.png`.
## Проверка
`SupernaturalXenotypes` (или компонент, где проверяются ксенотипы) и `SynthModels` fresh и reload; 0 ошибок текстур; поиск по Defs: у генов, способностей и ксенотипов мода не осталось `iconPath` на `UI/Icons/Genes/`, `UI/Icons/Xenotypes/`, `UI/Abilities/`.
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNeonGeneIcons/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
