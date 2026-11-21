# NeonSynthModels — синты всех поколений, ПАМ, Ник Валентайн, Иден (ответ Neon 57)

kind: integrate + run · assignee: gemini (Antigravity)

Ответ Neon: `Delegation/StoryContent/Synths`.

## Сделать
1. Разложи Def, HeroDef, предыстории, переводы.
2. SVG тел `Art/Bodies/...` → PNG 128 в `Textures/Things/TMM/Xenotypes/Synths/` с именами, которые ждут `BodyTypeDef`/`HeadTypeDef` (образец путей — супермутант: `Textures/Things/TMM/Xenotypes/SuperMutant/`). Иконки ксенотипов → `Textures/UI/Icons/Xenotypes/TMM/`.
3. Проба по образцу `Tests/InGameDemonXenotypeProbe.cs` (компонент `SynthXenotypes`): пешки каждого ксенотипа создаются, у них свои голова и тело, портреты south/east/north сохраняются в `Tools/Build/GeminiNeonSynthModels/`. Ник, ПАМ и Иден создаются реестром героев.
## Проверка
`SynthXenotypes` fresh; `HeroRegistry` fresh и reload; `SuperMutantXenotype` и `DemonXenotype` fresh (не сломаны); 0 ошибок текстур.
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNeonSynthModels/REPORT.md` (что сделано, изменения, прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).

> **Дополнение 22.11 (Claude):** значки 17 генов синтов уже лежат в `Textures/UI/Icons/TMM/Genes/<defName>.png` (ответ Neon 58). При встраивании генов ставь им `iconPath` `UI/Icons/TMM/Genes/<defName>` вместо ванильных из ответа 57.
