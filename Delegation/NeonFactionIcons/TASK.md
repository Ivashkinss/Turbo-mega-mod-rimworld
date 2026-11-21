# NeonFactionIcons — уникальные значки 15 фракций (ответ Neon 56)

kind: integrate + run · assignee: gemini (Antigravity)

Ответ Neon: `Delegation/StoryContent/FactionIcons`.

## Сделать
1. SVG `Art/FactionIcons/<defName>.svg` → PNG 128 в `Textures/World/TMM/FactionIcons/<defName>.png` (`Tools/svg_to_png.ps1`). Значки белые: проверь, что непрозрачные пиксели белые.
2. В каждом `FactionDef` (`Defs/FactionDefs/*.xml`) поставь `<factionIconPath>World/TMM/FactionIcons/<defName></factionIconPath>` (у минитменов заменить ванильный `World/WorldObjects/Expanding/Town`).
3. Лист предпросмотра всех 15 значков на тёмном фоне в цветах фракций → `Tools/Build/GeminiNeonFactionIcons/icons_sheet.png`.
## Проверка
`FactionHierarchy` fresh и reload, `RegionalWorld` fresh; 0 ошибок текстур.
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNeonFactionIcons/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
