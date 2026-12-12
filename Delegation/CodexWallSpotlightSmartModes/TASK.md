# CodexWallSpotlightSmartModes

kind: implement · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexWallSpotlightSmartModes.json`, а итоговый отчёт — в `Tools/Build/CodexWallSpotlightSmartModes/REPORT.md`.

## Цель

Развить настенный прожектор (`TMM_WallSpotlight`, `Source/WallSpotlight.cs`) в цикле **0.21**: добавить умные режимы работы (**Всегда включён**, **Авто-ночь**, **Только при тревоге**) с экономией энергии и тактическую подсветку врагов в луче, полностью совместимую со старыми сохранениями.

## Архитектура и требования

1. **Режимы работы настенного прожектора (`Source/WallSpotlight.cs`, `Defs/ThingDefs_Buildings/Buildings_WallSpotlight.xml`):**
   - Добавить enum `WallSpotlightMode { AlwaysOn = 0, AutoNight = 1, AlertOnly = 2 }` в `CompWallSpotlight`:
     - Поле `private WallSpotlightMode mode = WallSpotlightMode.AlwaysOn;` сохранять в `PostExposeData()` через `Scribe_Values.Look(ref mode, "mode", WallSpotlightMode.AlwaysOn)` — старые сейвы без этого поля по умолчанию работают как раньше (`AlwaysOn`).
     - Кнопка-гизмо переключения режима в `CompGetGizmosExtra()` (для `Faction == Faction.OfPlayer`): циклическое переключение или меню выбора режима + понятный статус в `CompInspectStringExtra()`.
     - **Поведение и питание:**
       - `AlwaysOn`: светит всегда, когда есть питание и рубильник `Flickable` включён.
       - `AutoNight`: автоматически проецирует луч, когда уличный свет падает ниже порога (`map.skyManager.CurSkyGlow < 0.5f`), и гасит луч днём (при прожжённой/дневной экономии потребления через `CompPowerTrader.PowerOutput = -baseConsumption * 0.1f` в режиме ожидания или `0f`, а когда светит — `-baseConsumption`). При смене на неактивный рубильник `Flickable` или отключение электросети прожектор всегда остаётся погашенным.
       - `AlertOnly`: зажигается и проецирует луч только когда на карте есть активная враждебная угроза для игрока (по `map.attackTargetsCache.TargetsHostileToFaction(Faction.OfPlayer)` с учётом `!ThreatDisabled` и `GenHostility.IsActiveThreatToPlayer`), и переходит в дежурный режим без луча, когда угроз нет.
2. **Тактическая подсветка целей в луче (`Defs/HediffDefs/Hediffs_WallSpotlight.xml` + `Source/WallSpotlight.cs`):**
   - Добавить скрытый/чистый боевой `HediffDef` `TMM_Hediff_SpotlightIlluminated` (не влияет на здоровье/боль/сознание; через `HediffStage`: лёгкий дебафф скрытности/уклонения или модификатор уклонения `MeleeDodgeChance -0.08` + локализованная метка/описание в `Languages/Russian/DefInjected/HediffDef/Hediffs_WallSpotlight.xml`). Дополнительно интегрировать в расчёт меткости выстрела или `CompWallSpotlight`: враждебные пешки, стоящие в освещённой клетке прожектора (`light.LightsCell(map, cell)`), получают `TMM_Hediff_SpotlightIlluminated` (не более 1 экземпляра, `HediffComp` или тик снятия `RemoveHediff` при выходе из луча / выключении / разрушении прожектора).
   - Проверить: союзные колонисты, нейтралы и пешки в луче обычных ванильных ламп **не** получают этот hediff.
3. **Локализация:**
   - Добавить `Languages/English/Keyed/WallSpotlight.xml` и `Languages/Russian/Keyed/WallSpotlight.xml` (название гизмо, подсказка, названия всех 3 режимов, строка инспекта), а также `Languages/Russian/DefInjected/HediffDef/Hediffs_WallSpotlight.xml`. Все пользовательские строки только через `.Translate()`.

## Живые проверки (обязательно)

1. Расширь `Tests/InGameWallSpotlightProbe.cs` и `Tools/test_live_wall_spotlight.ps1` (проверь наличие строгого фильтра `Could not find think node with key|Could not resolve cross-reference|Could not resolve reference to object with loadID|Could not find class|missing reference|Failed to load reference|Could not load reference`):
   - Переключение режимов через гизмо, сохранение/загрузка режимов `AutoNight` и `AlertOnly` без потери `mode`;
   - `AutoNight`: днём луч погашен (`glow == 0`), при сумерках/ночи (`skyGlow < 0.5`) прожектор зажигается сам (`glow >= 0.5`);
   - `AlertOnly`: в мирной обстановке луч погашен, при спавне активного враждебного рейдера на карте луч автоматически включается, при удалении/гибели угрозы — гаснет;
   - Подсветка цели: враждебная пешка в освещённой клетке получает `TMM_Hediff_SpotlightIlluminated`, союзный колонист рядом **не** получает, после ухода врага из луча или отключения прожектора hediff снимается;
   - Существующие проверки крепления к стене, снятия темноты и сноса стены с `16` fresh + `6` reload продолжают проходить полностью.
2. Собери **единую** `Assemblies/TurboMegaMod.dll` (`.\Tools\build_assembly.ps1`) и прогони на этом одном итоговом SHA-256:
   - `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`);
   - `.\Tools\test_live_wall_spotlight.ps1`;
   - `.\Tools\test_live_watchtower_guard.ps1`;
   - `.\Tools\test_live_save_fixtures.ps1` (все 4 старых сейва);
   - `.\Tools\test_component.ps1 -Component FactionApparel -FullSet -UseBuiltAssembly` (включает пакеты #81–#86).
3. Убедись, что `Assemblies/TurboMegaMod.TestProbe.dll` удалена, процессы `RimWorld` закрыты, а во всех логах `runtimeErrors=0`, `unresolvedReferences=0`, `gpuLost=false`.

## Ограничения и формат сдачи

- Запрещено изменять `Delegation/QUEUE.json`, пакет Неона (#87), делать `git commit` / `git push` или использовать inline `[Reflection.Assembly]::LoadFrom`.
- В `Tools/Build/CodexWallSpotlightSmartModes/REPORT.md` приведи итоговый `SHA-256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1`, таблицу всех прогонов с профилями, числом проверок, `runtimeErrors`, `unresolvedReferences` и списком изменённых/новых файлов.
