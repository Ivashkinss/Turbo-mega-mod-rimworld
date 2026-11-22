# NeonInstituteRelay — телепорты Института (ответ Neon 62)

kind: integrate + run · assignee: gemini (Antigravity) · после NeonFactionEvents

Ответ Neon: `Delegation/StoryContent/InstituteRelay`. Промпт: `Delegation/Hydrogen/62-Neon-InstituteTeleport-CODE-PROMPT.md`.

## Сделать
1. Встроить код, дефы, языки, арт (SVG → PNG: площадка 256 px в `Textures/Things/Building/TMM/RelayPad/`, гизмо 128 px в `Textures/UI/Icons/TMM/Gizmos/`, флек 64 px), пробу (компонент `InstituteRelay` в `test_component.ps1`, ждёт `InstituteRelayProbe.json` и `InstituteRelayUiProbe.json`).
2. Все `// CHECK API` сверить по сборке и исправить. `// CHECK integration WorldTraffic` — подключить прыжки караванов Института к нашему мировому трафику (`Source/WorldTraffic*.cs`), не ломая остальные фракции. `// TODO story` — оставить и перечислить.
3. Опасные места (Codex их проверит): спаун/деспаун пешек при телепорте и отходе, похищение, списание ресурса за прыжок ровно один раз, сохранение посреди прыжка/перезарядки.
## Проверка
`InstituteRelay` fresh + reload; регрессия `WorldTraffic`, `FactionHierarchy`, `VehicleRaid` на той же DLL; 0 ERROR.
- Папку ответа Neon создаёт пользователь. **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.**
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (сначала склей части по порядку в один файл в Inbox); SVG — по образцу `Tools/stage_neon_art.ps1`.
- Собрать: `./Tools/build_assembly.ps1`; API сверять `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры за краем экрана держит `Tools/hide_test_windows.ps1`.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNeonInstituteRelay/REPORT.md` (что сделано, что изменено, прогоны с SHA256 DLL, «Куда смотреть Claude»).