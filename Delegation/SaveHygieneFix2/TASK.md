# SaveHygieneFix2 — правки по второму отказу Codex

kind: implement + run · assignee: gemini (Antigravity)

Codex повторно отклонил SaveHygiene и миграцию героев: `Tools/Build/CodexSaveHygieneRecheck/REPORT.md` (там готовый дифф). Работать в текущем рабочем дереве (твои незакоммиченные SaveHygieneFix/EquipmentApparelFix и т. д. не откатывать).

## 1. SaveHygiene.cs — применить дифф Codex как есть
Связь и ссылку журнала удалять **только** для `null` и `Discarded`. Всё остальное, что не найдено в обходе, — оставлять и писать в DevMode-лог. Ветку `!hasHolder || Destroyed` убрать в обоих местах. Причина: квест (`QuestPart_DropPods.items`) сохраняет пешку глубоко без держателя.

## 2. HeroRegistry.cs — миграция старых сохранений
Отличай «поле отсутствует в сейве» от «сохранено значение»: в `ExposeData` после `Scribe_Values` при `Scribe.mode == LoadSaveMode.PostLoadInit` (или по флагу-маркеру, например `int recordVersion`, по умолчанию 0 у старых записей).
- Старая запись (`recordVersion == 0`): `appearanceApplied = true` (внешность не переприменять — игрок мог сменить стрижку).
- Имя старой записи: переводить, только если текущее имя **точно совпадает** с автоименем def на английском или на русском (`BuildName` для обоих языков); тогда `lastAutoName` = это имя. Иначе `lastAutoName` = текущее имя не трогать как «ручное» (оставить имя из сейва, перевода нет).
- **То же для `signatureGearApplied`** (добавлен в EquipmentApparelFix/MeleeAnimBeerError): у старой записи (`recordVersion == 0`) ставь `signatureGearApplied = true`, иначе при первой загрузке старого сейва `EnsureHeroSignatureEquipment` заменит оружие и снимет одежду, которые игрок дал герою. В пробе старой записи проверь: у героя с оружием игрока после загрузки оружие то же.
- Новые записи: `recordVersion = 1`, поведение как сейчас.

## 3. Проба
- В `Tests/InGameHeroRegistryProbe.cs`: сценарий старой записи — до сохранения обнулить `recordVersion`, `lastAutoName`, `appearanceApplied` у героя с ручным именем и стрижкой; после перезагрузки имя и стрижка сохранены. И второй герой с английским автоименем — после загрузки имя переведено.
- Квестовый сценарий Codex (пешка напрямую в `QuestPart_DropPods.items`, не в WorldPawns, со связью Spouse к колонисту) — если собрать без больших затрат; если нет — объясни в отчёте.

## Проверка
`HeroRegistry`, `VehicleFrameworkProbe`, `StoryEngine` fresh + reload на одной DLL; 0 ERROR.
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiSaveHygieneFix2/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
