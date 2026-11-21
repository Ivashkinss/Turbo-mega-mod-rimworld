# LegendaryFix — исправления по ревью Codex легендарок

kind: implement + run · assignee: gemini (Antigravity) · afterTask: NightChangesFix

Спецификация — `Tools/Build/CodexLegendaryReview/REPORT.md`, исправь **все P1**:
1. Уникальность во всех путях создания (`Source/LegendaryItems.cs`): проверка при `PostSpawnSetup`/создании любого экземпляра (второй экземпляр → заменить обычным аналогом или уничтожить с сообщением — выбери и опиши), сверка реестра с живыми экземплярами и их держателями после загрузки (включая экипировку и груз).
2. Выдача наградой: слот фиксируется только после подтверждённого владельца; при отказе — резерв освобождается.
3. Перезарядка Кольта (`Source/EquipmentSlots.cs`): сначала списать пули, потом добавить заряды, атомарно, с откатом.
4. Дик Роман: защищённого Дика нельзя убить казнью пленника (`ExecutionUtility` / `Pawn.Kill` — Harmony-проверка «пока не ослаблен бурой»), сохранение/загрузка статуса защиты.
5. Эффекты попаданий (казнь, поджог): только при подтверждённом оружии-источнике (`dinfo.Weapon`) и ненулевом фактическом уроне.
6. `Defs/ThingDefs/Borax.xml` — убрать сомнительный `MayRequire="!..."`; без DLC должна быть одна корректная ссылка `damageDef`.
## Проба
Расширь `Tests/InGameLegendaryProbe.cs`: второй экземпляр через `ThingMaker` не остаётся в мире; выдача капсулой при нехватке места не блокирует слот; перезарядка при отказе списания не даёт патронов; казнь пленного Дика невозможна до буры и возможна после.
## Проверка
`Legendary` (3 прогона подряд), `SupernaturalGenes`, `HeroRegistry`, `Equipment` — fresh; 0 ошибок.
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiLegendaryFix/REPORT.md` (по каждому P1: как исправлено, файл:строка).
