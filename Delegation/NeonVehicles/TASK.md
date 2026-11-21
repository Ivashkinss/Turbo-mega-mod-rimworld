# NeonVehicles — машины и винтокрылы фракций на Vehicle Framework (ответ Neon 52)

kind: integrate + run · assignee: gemini (Antigravity)

Ответ Neon: `Delegation/StoryContent/Vehicles`.

## Сделать
1. Разложи XML (`Defs/VehicleDefs/...`, исследования, рецепты, RU) и SVG `Art/Vehicles/<defName>_<rot>.svg` → PNG 256 в `Textures/Things/Vehicles/TMM/<defName>/<defName>_<rot>.png` (`Tools/svg_to_png.ps1`). Пикап охотников `TMM_Vehicle_HunterTruck` уже есть — Neon мог его дополнить, сохрани рабочие поля (`shaderType CutoutComplex`, квадратный `drawSize`, без `AccelerationRate`).
2. Сверь поля VF через `Tools/cecil_fields.ps1 -Dll Components/VehicleFramework/1.6/Assemblies/Vehicles.dll -Type <тип>`.
3. Дополни `Tests/InGameVehicleFrameworkProbe.cs`: для каждой новой машины — спавн и проверка, что она есть; для одной наземной — поездка (как у пикапа). Винтокрыл: спавн и запуск без ошибок.
## Проверка
`VehicleFrameworkProbe` fresh и `Tools/test_vehicle_framework_reload.ps1`; `OutpostCaravan` fresh и reload.
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNeonVehicles/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
