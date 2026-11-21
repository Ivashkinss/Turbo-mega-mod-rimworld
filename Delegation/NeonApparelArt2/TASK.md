# NeonApparelArt2 — досборка: графика одежды фракций и именных вещей (ответы Neon 50 и 51)

kind: integrate + run · assignee: gemini (Antigravity)

Ответ Neon: `Delegation/StoryContent/ApparelArt`.

Повтори после NeonApparelArt для ответов, пришедших позже (в том числе из `Delegation/Hydrogen/Inbox` с именами `50_*`/`51_*`): разложи новые SVG и запусти установщик ещё раз — он обрабатывает все вещи в папке и не ломает уже установленные. Ставь всё, что уже лежит в папке (Neon присылает по одной вещи за ответ). Для ответов, пришедших позже, Claude выдаст новую задачу.

## Сделать
1. Вытащи все SVG `Art/Apparel/<defName>_<south|north|east>.svg` в `Delegation/StoryContent/ApparelArt/Art/Apparel/`.
2. `./Tools/install_apparel_art.ps1 -Staged Delegation/StoryContent/ApparelArt/Art/Apparel` — он пересчитывает вещь на 5 телосложений, делает значок и меняет `texPath`/`wornGraphicPath`.
3. Собери лист предпросмотра: для 6 вещей (2 Shell, 2 силовые, 2 головные) наложи PNG на ванильные шаблоны тел `Tools/Build/ArtTemplates/Naked_<Body>_<rot>.png` (как в истории Claude, `System.Drawing`) и положи `Tools/Build/GeminiNeonApparelArt/fit_sheet.png`.
## Проверка
`FactionApparel`, `SignatureGear`, `HeroRegistry` (герои надевают именные вещи) — fresh; 0 ошибок текстур.
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNeonApparelArt2/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
