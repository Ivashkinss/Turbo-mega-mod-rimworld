# NeonRaceBodies — тела гулей, левиафанов, женское тело супермутанта, 2 предмета (ответ Neon 59)

kind: integrate + run · assignee: gemini (Antigravity)

Ответ Neon: `Delegation/StoryContent/RaceBodies`. Промпт: `Delegation/Hydrogen/59-Neon-RaceBodies-SVG-PROMPT.md`. Делать после NeonGeneIcons (те же папки значков генов).

## Сделать
1. XML: BodyTypeDef гуля, левиафана, женского супермутанта; гены; патчи ксенотипов; RU.
2. Тела SVG → PNG по пайплайну супермутанта (`Textures/Things/TMM/Xenotypes/<Race>/Naked_TMM_<X>_<rot>.png`, размер как у существующих `Naked_TMM_SuperMutant_*`). Значки генов → `Textures/UI/Icons/TMM/Genes/`. Архив → `Textures/Things/Item/Equipment/TMM/` (`install_art.ps1`), бассейн → `Textures/Things/Building/TMM/TMM_LitHydroponicsBasin/` (Graphic_Multi), заменить `texPath`.
3. Женское тело супермутанта: выбор тела по полу кодом (минимально: постфикс там, где ген `TMM_Body_SuperMutant` назначает `bodyType`, или в `PawnGenerator` после генерации — женщинам с этим ксенотипом `TMM_SuperMutantFemale`). Существующих супермутанток в сохранениях не трогать без причины; описать в отчёте.
4. Портреты: по пешке каждой расы и пола на тёмном фоне → `Tools/Build/GeminiNeonRaceBodies/portraits.png`.
## Проверка
Компонент с ксенотипами fresh + reload, 0 ошибок текстур и 0 ERROR.
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNeonRaceBodies/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
