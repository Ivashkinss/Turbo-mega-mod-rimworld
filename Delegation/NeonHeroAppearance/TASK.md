# NeonHeroAppearance — уникальная внешность героев (ответ Neon 55)

kind: integrate + run · assignee: gemini (Antigravity)

Ответ Neon: `Delegation/StoryContent/HeroAppearance`.

## Сделать
1. `Patches/HeroAppearance_Core.xml` (в нём сейчас образец для Дина — замени целиком ответом Neon) и `Patches/HeroAppearance_DLC.xml`.
2. Новые причёски/бороды Neon (`TMM_Hair_*`, `TMM_Beard_*`): XML в `Defs/StyleDefs/`, SVG → PNG 128 в `Textures/Things/Pawn/Humanlike/Hairs/TMM/<defName>_<rot>.png` (бороды — `Beards/TMM`).
3. Проверь, что все значения существуют: скрипт сверки defName причёсок/бород/голов/татуировок с `Data/*/Defs` и нашими.
## Проверка
`HeroRegistry` fresh и reload (проверка `HeroAppearanceApplied`), `FactionHierarchy` fresh (портреты). Сохрани 6 портретов героев (способ — `Tests/InGameDemonXenotypeProbe.cs`, `PortraitsCache`) в `Tools/Build/GeminiNeonHeroAppearance/`.
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNeonHeroAppearance/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
