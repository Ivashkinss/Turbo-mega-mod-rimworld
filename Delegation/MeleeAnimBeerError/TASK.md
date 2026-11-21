# MeleeAnimBeerError — ошибка Melee Animation «Failed to find random verb for weapon 'Beer'»

kind: implement + run · assignee: gemini (Antigravity)

21.11 в прогоне `SignatureGear` встроенный Melee Animation написал ERROR: `Failed to find random verb for weapon 'Beer689' on pawn Semyon`. Пешка держала пиво как оружие. Повторно не воспроизвелось.

## Сделать
В ванильной RimWorld колонист может драться подручными вещами (бутылка пива, кусок дерева и т. п.) — это не баг генерации. Ошибку выдаёт встроенный Melee Animation (`Components/MeleeAnimation`): у таких вещей нет своих инструментов ближнего боя, и он не находит «random verb».
1. Найди в Melee Animation метод, который пишет `Failed to find random verb for weapon` (Cecil по его DLL в `Components/MeleeAnimation/.../Assemblies`, `Tools/cecil_methods.ps1` с указанием сборки или `check_assembly_refs`/свой скрипт по образцу).
2. В нашем моде добавь Harmony-патч совместимости (новый `Source/MeleeAnimationCompat.cs`, `[StaticConstructorOnStartup]`, патч только если тип найден): для подручного оружия без собственных `tools` анимация берёт обычный удар пешки (кулак/базовый verb) или тихо пропускает выбор анимации — без ERROR в логе, без поломки боя.
3. Тест: колонист с пивом и с куском дерева в руках бьёт противника в ближнем бою — урон наносится, ошибок нет. Добавь сценарий в пробу `MeleeAnimation` (или новую короткую).
## Проверка
`MeleeAnimation` fresh, `SignatureGear` и `Hospitality` fresh — 0 ошибок.
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiMeleeAnimBeerError/REPORT.md` (что сделано, изменения, прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
