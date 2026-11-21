# SaveHygieneFix — исправления по ревью Codex (гигиена сохранений, внешность и имена героев)

kind: implement + run · assignee: gemini (Antigravity) · afterTask: NeonApparelArt

Codex не принял `VehiclesSaveHygieneReview` (`Tools/Build/CodexVehiclesSaveHygieneReview/REPORT.md`). Claude подготовил исправление патчем: `Delegation/SaveHygieneFix/fix.patch` (`git apply Delegation/SaveHygieneFix/fix.patch`).

## Что в патче
1. `Source/SaveHygiene.cs`: связь снимается **только** если другая пешка null, Discarded или уничтожена живой (`Destroyed && !Dead`). Отсутствие в нашем обходе держателей теперь только пишется в лог в DevMode. Записи `RelationshipRecords` — так же; `CleanupUnusedRecords` больше не вызывается; при исключении — предупреждение, без ручного `rels.Remove`.
2. `Source/HeroRegistry.cs`: в `HeroRecord` новые сохраняемые поля `appearanceApplied` (внешность из def применяется один раз, стрижка игрока сохраняется) и `lastAutoName` (имя переводится, только пока игрок его не менял).

## Сделать
1. Примени патч, собери. Если не применяется (код поменялся) — внеси те же правки вручную.
2. В `Tests/InGameHeroRegistryProbe.cs` добавь проверки: (а) после reload герой, которому игрок сменил причёску, её сохранил; (б) переименованный игроком герой не переименовывается обратно.
3. Сценарий из ревью для гигиены: пешка-пассажир машины VF (водитель + пассажир с живым родственником в колонии) — после сохранения и загрузки связь родства на месте. Добавь в `Tests/InGameVehicleFrameworkProbe.cs`.
## Проверка
`HeroRegistry`, `VehicleFrameworkProbe`, `StoryEngine`, `OutpostCaravan` — fresh и reload; 0 ошибок, 0 нерешённых ссылок.
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiSaveHygieneFix/REPORT.md`.
