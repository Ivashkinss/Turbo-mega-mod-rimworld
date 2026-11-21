# VehicleCaravanCheck — пикап в караване и на карте мира

kind: run (+ мелкие правки только в `Defs/VehicleDefs/Vehicles_TMM.xml` и `Tests/InGameVehicleFrameworkProbe.cs`) · assignee: gemini (Antigravity)

Пикап охотников (`TMM_Vehicle_HunterTruck`, Vehicle Framework) спавнится, ездит по карте колонии, сохраняется. Не проверено: **караван на машине по карте мира**.

## Сделать
Дополни `Tests/InGameVehicleFrameworkProbe.cs` новым этапом (флаг тот же): заправить пикап, посадить двух колонистов, сформировать караван VF с машиной (API VF — найди через `Tools/cecil_methods.ps1`/`cecil_fields.ps1` по `Components/VehicleFramework/1.6/Assemblies/Vehicles.dll`, например `CaravanFormingUtility`/`VehicleCaravan`), отправить к соседней клетке мира, дождаться прибытия, проверить расход топлива, сохранить и загрузить.
Если механизм VF на 1.7 ломается — опиши где (стек, метод), не чини сам DLL VF.
## Проверка
`VehicleFrameworkProbe` fresh и `Tools/test_vehicle_framework_reload.ps1`; `OutpostCaravan` fresh (пешие караваны к аванпостам не сломаны).
## Общие правила
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiVehicleCaravanCheck/REPORT.md` (что сделано, изменения, прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
