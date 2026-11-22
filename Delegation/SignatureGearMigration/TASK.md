# SignatureGearMigration — флаг именных вещей для старых сохранений

kind: implement + run · assignee: gemini (Antigravity) · маленькая, взять сразу после текущей

В `Source/HeroRegistry.cs` миграция старых записей (`if (r.recordVersion == 0)`, ~стр. 127) ставит `appearanceApplied = true`, но не `signatureGearApplied`. В старом сейве поле отсутствует → `false` → `EnsureHeroSignatureEquipment` при первой загрузке заменит оружие и снимет одежду, которые игрок дал герою.

## Сделать
1. В блок миграции: `r.signatureGearApplied = true;`.
2. Проверь порядок: не вызывается ли `EnsureHeroSignatureEquipment` для старой записи **раньше** этой миграции (при загрузке/`GetOrCreate` до `FinalizeInit`). Если да — делай миграцию в `ExposeData` при `PostLoadInit` (там, где `recordVersion` прочитан как 0), а не в `SyncLocalizedNames`.
3. Проба `HeroRegistry` (сценарий старой записи): у героя с оружием и курткой игрока, `recordVersion=0`, `signatureGearApplied=false` — после reload оружие и одежда те же.
## Проверка
`HeroRegistry` fresh + reload, `SignatureGear` fresh; 0 ERROR.
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiSignatureGearMigration/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
