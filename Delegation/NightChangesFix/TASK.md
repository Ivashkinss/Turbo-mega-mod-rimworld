# NightChangesFix — исправления по ревью Codex ночных правок

kind: implement + run · assignee: gemini (Antigravity) · afterTask: EquipmentApparelFix

Спецификация — `Tools/Build/CodexNightChangesReview/REPORT.md`, исправь **все P1**:
1. `Source/OutpostCaravanLogistics.cs` — откат подготовки серебра: запись за стопкой держится до подтверждённого размещения; `GenPlace` и `TryAdd` проверяются; при невозможности вернуть — в `StoryPaymentLimbo.Hold`. Отмена миссии возвращает серебро миссии на склад (или оставляет у носильщика с явным сообщением — выбери и опиши).
2. `Source/StoryPayment.cs` `ExecuteSplitOff` — фиксировать выделенную стопку до обработчиков; при исключении восстанавливать только подтверждённо возвращённое количество.
3. `Source/StoryPaymentLimbo.cs` — при выкладке не снимать вещь из держателя до успешного спавна (или вернуть в `finally`), проверять владение.
4. `Source/StoryPawnTransfer.cs` — незавершённый откат хранить до подтверждения `WorldPawns`; шаги отката идемпотентны (повторный вызов не удаляет пешку повторно из нового держателя).
## Проба
Расширь `Tests/InGameOutpostCaravanProbe.cs`, `Tests/InGameStoryHotelProbe.cs`/`InGameStoryStagesProbe.cs` сценариями отказа (через `TestMode` хуки): отказ размещения при откате серебра, исключение в обработчике `SplitOff`, неудачная выкладка из Limbo, исключение в `PassToWorld`.
## Проверка
`OutpostCaravan`, `StoryHotel`, `StoryStages`, `Outposts` — fresh и reload; 0 ошибок.
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNightChangesFix/REPORT.md` (по каждому P1: как исправлено, файл:строка).
