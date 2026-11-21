# MeleeAnimBeerError — ошибка Melee Animation «Failed to find random verb for weapon 'Beer'»

kind: implement + run · assignee: gemini (Antigravity)

21.11 в прогоне `SignatureGear` встроенный Melee Animation написал ERROR: `Failed to find random verb for weapon 'Beer689' on pawn Semyon`. Пешка держала пиво как оружие. Повторно не воспроизвелось.

## Сделать
1. Найди, кто даёт пешке пиво в руки как оружие: генерация пешек фракций/гостей Hospitality/наш код (`Source/`), Odyssey, VEF. Поиск по логам `TestRuns/*/stdout.log` за неделю (`Beer` рядом с `equipment`/`Primary`), чтение кода.
2. Если источник — наш код: исправь. Если Melee Animation (встроенный, `Components/MeleeAnimation`) — добавь в наш мод безопасный Harmony-префикс, который пропускает анимацию для оружия без verb'ов ближнего боя, вместо ERROR.
3. Напиши, как воспроизвести (если удалось).
## Проверка
`MeleeAnimation` fresh, `SignatureGear` и `Hospitality` fresh — 0 ошибок.
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiMeleeAnimBeerError/REPORT.md` (что сделано, изменения, прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
