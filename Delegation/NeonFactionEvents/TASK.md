# NeonFactionEvents — 30 случайных событий фракций (ответ Neon 61)

kind: integrate + run · assignee: gemini (Antigravity) · после NeonVehicleRaids

Ответ Neon: `Delegation/StoryContent/FactionEvents`. Промпт: `Delegation/Hydrogen/61-Neon-FactionEvents-CODE-PROMPT.md`.

## Сделать
1. Встроить код, дефы, языки, пробу (компонент `FactionEvents` в `test_component.ps1`).
2. Все `// CHECK API` сверить по сборке (`Tools/cecil_methods.ps1`) и исправить; `// TODO story` — оставить и перечислить в отчёте.
3. Атомарность выдач/списаний (сначала проверка, потом действие) — это любимое место отказов Codex: проверь каждое событие с серебром/предметами/пешками.
## Проверка
`FactionEvents` fresh (+reload, если у компонента есть сохранение); регрессия `FactionHierarchy`, `StoryEngine`, `RegionalWorld` на той же DLL; 0 ERROR.
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiNeonFactionEvents/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).

## Заметки Claude (сверка API до встраивания, 22.11)
- `Find.UniqueIDsManager.GetNextLetterID()` — есть (`RimWorld.UniqueIDsManager`).
- `DropPodUtility.DropThingsNear` — 10 параметров (+ `allowFogged`, `faction`); 8 аргументов Neon пройдут, если хвостовые необязательные — проверит компилятор.
- `TileFinder.TryFindNewSiteTile(out siteTile, 3, 10, false, null, origin)` — **ошибка**: шестой аргумент попадает в `selectLandmarkChance` (float). Нужна перегрузка `TryFindNewSiteTile(out PlanetTile tile, PlanetTile nearTile, int minDist, int maxDist, bool allowCaravans, List<LandmarkDef> ...)`, переменная `PlanetTile`.
- `SiteMaker.MakeSite(SitePartDef, PlanetTile, Faction, bool, float?, WorldObjectDef)` — тайл `PlanetTile`.
- `CaravanIncidentUtility.SetupCaravanAttackMap(caravan, List<Pawn>, bool)`, `LordJob_ExitMapBest(LocomotionUrgency, bool, bool)`, `Game.UpdatePlay()` — есть.
- 22.11 вечер: Claude разложил ответ во временную папку и собрал его вместе с текущим Source — код и проба компилируются. Исправлено: `SendSimpleLetter(..., map)` → `new LookTargets(map.Parent)` (3 места); `int tile` → `PlanetTile tile ... PlanetTile.Invalid`; `TraitDefOf.FastLearner/Tough` → `DefDatabase<TraitDef>.GetNamed`; `TryFindNewSiteTile` → перегрузка с `nearTile`. Все 30 `workerClass` найдены, фракции существуют. Осталось: копирование в проект, игровые прогоны.
