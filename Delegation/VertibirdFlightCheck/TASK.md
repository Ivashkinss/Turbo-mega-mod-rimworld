# VertibirdFlightCheck — винтокрыл реально летает

kind: run (+ малые правки) · assignee: gemini (Antigravity)

В NeonVehicles проба проверила только «двигатель запущен и launcher готов» (`Vertibird_EngineStartedAndLauncherReady`). Настоящий полёт не проверен, а аэро-часть Vehicle Framework в 1.7 работает без AssetBundles — это риск.

## Сделать (в `Tests/InGameVehicleFrameworkProbe.cs`, итераторами по реальным тикам)
1. Винтокрыл Братства с пилотом и пассажиром взлетает с карты колонии к соседнему тайлу (через API launcher'а VF, как делает кнопка «Запуск»), долетает, приземляется/формирует караван или объект на тайле. Проверки: объект в полёте существует, через N тиков прибыл, экипаж цел, топливо уменьшилось.
2. Сохранение в полёте и загрузка (`test_vehicle_framework_reload.ps1`): полёт продолжается и завершается, 0 unresolved references.
3. Если полёт в 1.7 не работает — не чинить VF вслепую: опиши ошибку и предложи (а) убрать постройку винтокрылов из 0.17 (оставить только у фракций как декор/рейды) или (б) минимальную правку. Решит Claude.
## Проверка
`VehicleFrameworkProbe` fresh + reload, 0 ERROR.
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiVertibirdFlightCheck/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
