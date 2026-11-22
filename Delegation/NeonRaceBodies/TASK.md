# NeonRaceBodies — тела гулей, левиафанов и супермутантки (ответ Neon 59), код

kind: implement + run · assignee: gemini (Antigravity)

Ответ Neon: `Delegation/StoryContent/RaceBodies/59_1.md`, `59_2.md`. **Claude уже сделал (22.11):** все PNG растрированы и лежат на месте — `Textures/Things/TMM/Xenotypes/{Ghoul,Leviathan}/Naked_TMM_<Race>_{south,north,east}.png`, значки `Textures/UI/Icons/TMM/Genes/TMM_Body_{Ghoul,Leviathan}.png`; архив и гидропонный бассейн встроены. SVG супермутантки не растрированы — сделай их сам (`svg_to_png.ps1`, 128, `Textures/Things/TMM/Xenotypes/SuperMutant/Naked_TMM_SuperMutantFemale_<rot>.png`).

## Проблема ответа Neon
XML Neon (BodyTypeDef, гены, патчи ксенотипов, RU) ссылается на несуществующие классы `TurboMegaMod.Gene_ForceBodyType` и `TurboMegaMod.GeneCustomBodyExtension`. В моде тело супермутанта делает `Source/SuperMutantBody.cs` (`Gene_SuperMutantBody` + постфикс `PawnGenerator.GeneratePawn` + одежда рисуется как на Hulk).

## Сделать
1. **Обобщить `SuperMutantBody` в общий механизм**: `GeneCustomBodyExtension` (`bodyType`, `femaleBodyType` (необязательно), `apparelBodyType` — какое ванильное тело использовать для текстур одежды: Hulk для мутантов, Thin для гуля, Male для левиафана) и `Gene_ForceBodyType`. Супермутант переводится на него без изменения поведения (существующие пешки и сохранения — те же тела). Женщинам-супермутантам — `TMM_SuperMutantFemale`, если задан `femaleBodyType`.
2. Положить XML Neon из 59 (BodyTypeDef гуля, левиафана, супермутантки; гены; патчи `Patches/Xenotype_*Body.xml`; RU `Genes_RaceBodies.xml`), поправив под итоговые классы. Пешки этих ксенотипов в старых сохранениях: тело меняется при загрузке или остаётся — выбери безопасно и опиши.
3. Портреты: гуль, левиафан, супермутант (м/ж) голые и в одежде → `Tools/Build/GeminiNeonRaceBodies/portraits.png`.
## Проверка
`SuperMutantXenotype`, `GhoulXenotype`, `LeviathanXenotype`, `SupernaturalGenes` fresh (+ reload, если у компонента есть); 0 ERROR, 0 ошибок текстур.
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNeonRaceBodies/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
