# NeonVehicleRaids — рейды и визиты фракций на технике (ответ Neon 60)

kind: integrate + run · assignee: gemini (Antigravity)

Ответ Neon: `Delegation/StoryContent/VehicleRaids`. Промпт: `Delegation/Hydrogen/60-Neon-VehicleRaids-CODE-PROMPT.md`. Делать после VertibirdFlightCheck.

## Сделать
1. Встроить код, дефы, патчи, RU/EN, пробу (зарегистрировать компонент `VehicleRaid` в `test_component.ps1`).
2. Все `// CHECK VF` сверить по сборке VF (`Tools/cecil_methods.ps1`, `cecil_fields.ps1`) и исправить; список в отчёт.
3. Если ИИ VF не умеет вести машину/стрелять из турели в 1.7 — реши минимально (экипаж высаживается) и опиши.
## Проверка
`VehicleRaid` fresh + reload; регрессия `VehicleFrameworkProbe`, `WorldTraffic`, `FactionHierarchy` на той же DLL; 0 ERROR.
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNeonVehicleRaids/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
