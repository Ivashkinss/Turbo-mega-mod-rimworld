# CodexV025VisualModsIntegrationAudit

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexV025VisualModsIntegrationAudit.json`.

## Цель

Провести независимый аудит высокого риска пакета **v0.25 (интеграция 4 визуально-атмосферных модов + локальная установка Weathering вне git + русский перевод)** — в том числе новых патчей `Harmony` в `Source/VisualModsCompatibility.cs`, условной загрузки в `LoadFolders.xml`, отсутствия дубликатов `0Harmony.dll`, соблюдения лицензий (особенно исключения `Weathering` из git-репозитория) и совместимости с `ControlledFarming` (`GlowGrid`/`RoofGrid`) и `SaveFixtures` — и вынести однозначный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что сделано

1. **Интеграция 4 компонентов (все скачаны с Steam Workshop, без дубликатов `0Harmony.dll`, суммарно `24.63 MB`):**
   - `Components/WeatherReimagined/` (`EvilEyeGuy.WeatherReimagined`, ID `3838111458`, только 1.7, `1.67 MB`, `51` файл; `Assets.zip` опущен, так как все текстуры уже присутствуют в `Textures/` — `missing=0`). Подключается только в `<v1.7>` при `IfModNotActive="evileyeguy.weatherreimagined"`, папка `IsoRim/` — дополнительно при `IfModActive="peren.isorim17"`.
   - `Components/LivingWaters/` (`patrickschwarzer.rivers`, ID `3834245888`, 1.6 и 1.7, `7.67 MB`, `77` файлов).
   - `Components/Waves/` (`patrickschwarzer.waves`, ID `3831078430`, 1.6 и 1.7, `4.17 MB`, `52` файла).
   - `Components/QuietWonders/` (`choco.quietwonders`, ID `3822357701`, 1.6 и 1.7, `11.12 MB`, `147` файлов, включает оригинальный русский перевод).
2. **`Weathering` (`jongsh.weathering`, ID `3850358035`) НЕ включён в репозиторий:**
   - В корне мода указана строгая лицензия `All rights reserved` (запрет перепубликации без разрешения автора).
   - По решению пользователя скопирован только локально в `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Weathering` (вне git-репозитория) и добавлен в `<loadAfter>` `About/About.xml`.
3. **Метаданные и лицензии (`ThirdParty/`):**
   - Добавлены `WeatherReimagined.About.xml`, `LivingWaters.About.xml`, `Waves.About.xml`, `QuietWonders.About.xml`, `WeatherReimagined.LICENSE-IsoRim.txt`, `LivingWaters.CREDITS.txt`, `Waves.CREDITS.txt`, `QuietWonders.SoundCredits.txt`, `QuietWonders.CC0-1.0.txt` и записи в `ThirdParty/README.md`.
4. **Адаптеры совместимости (`Source/VisualModsCompatibility.cs`, вызван из `Source/RuntimeLocalization.cs`):**
   - Harmony id: `"turbomegamod.visualmods.compat"`; каждый патч проверяет, что загруженная сборка находится строго внутри соответствующей папки `Components/<Mod>/` (внешние standalone-моды не затрагиваются).
   - `RimWorldRivers.RiverMaterials.Load` — transpiler перенаправляет `ModContentPack.RootDir` на `Components/LivingWaters`.
   - `RimWorldWaves.WaveMaterials.Load` — transpiler перенаправляет `ModContentPack.RootDir` на `Components/Waves`.
   - `QuietWonders.QWPreview.get_Dir` — postfix перенаправляет каталог превью на `Components/QuietWonders/Previews`.
   - `WeatherReimagined.Fremdwetter.Einrichten` — transpiler перенаправляет `ModLister.GetActiveModWithIdentifier("choco.quietwonders", ...)` на `colonyproject.integrated`, если встроенный `QuietWonders` активен.
   - `WeatherReimagined.Neuigkeiten.Pruefen` — prefix возвращает `false` (подавление окна новостей внутри мегамода).
   - `WeatherReimagined.Erststart.Pruefen` — prefix возвращает `false` при `-quicktest` или `-tmm-*` в аргументах командной строки.
5. **Подключение (`LoadFolders.xml`, `About/About.xml`):**
   - В `LoadFolders.xml` добавлены условные записи с `IfModNotActive` для `<v1.6>` (LivingWaters, Waves, QuietWonders) и `<v1.7>` (все 4 + `IsoRim`).
   - В `About/About.xml` `<loadAfter>` добавлены `evileyeguy.weatherreimagined`, `patrickschwarzer.rivers`, `patrickschwarzer.waves`, `choco.quietwonders`, `jongsh.weathering`.
6. **Полный русский перевод (10 файлов, `245/245` ключей, `DIFF=0`, 0 ошибок XML):**
   - `Components/WeatherReimagined/Languages/Russian/`: `Keyed/{Eis,Erststart,LivingFire,WeatherReimagined}.xml` (`3+6+10+139=158`) + `DefInjected/{JobDef,TerrainDef,WorkGiverDef}/Eis.xml` (`1+4+3=8`).
   - `Components/LivingWaters/Languages/Russian/Keyed/Rivers.xml` (`39/39`).
   - `Components/Waves/Languages/Russian/`: `Keyed/Waves.xml` (`36/36`) + `DefInjected/StatDef/Stats_Waves.xml` (`4/4`).

## Доказательства на едином `SHA-256` `ae38b857842cffcfe14405aee9677cbf6aab66d9c2017dbe47d1bb9a7a04e911`

- `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`: `checked 3089 references, missing 0`.
- Все 4 сторонние DLL также проверены отдельно: `WeatherReimagined.dll` (`796/0`), `RimWorldRivers.dll` (`525/0`), `RimWorldWaves.dll` (`847/0`), `QuietWonders.dll` (`712/0`).
- `git diff --check HEAD`: `0`.
- Все **4/4** живых набора прошли с первого раза на одном `SHA-256` (`ae38b857842cffcfe14405aee9677cbf6aab66d9c2017dbe47d1bb9a7a04e911`) с `runtimeErrors=0`, `gpuLost=false`, `localization.passed=true`:
  - `TestRuns/ComponentErrorsSweep-FullSet-20261227-233550` (`24/24`, все 4 сборки загружены: `WeatherReimagined 0.0.0.0`, `RimWorldRivers 1.6.2.0`, `RimWorldWaves 1.5.4.0`, `QuietWonders 1.1.16.0`; 0 `FileNotFoundException`, 0 `[WR] Weather choice for Quiet Wonders is off`, 0 ошибок шейдеров/текстур, `[TMM probe] ... errors: 0`)
  - `TestRuns/Farming-FullSet-20261227-233734` (`124/124`)
  - `TestRuns/Outdoor-FullSet-20261227-233912` (`27/27`)
  - `TestRuns/LiveSaveFixtures-20261227-234056` (`4/4`: `Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`, `unresolvedReferences=0`)
- `Assemblies/TurboMegaMod.TestProbe.dll` отсутствует, процессов `RimWorld` нет.

## Особо проверить при аудите

- Безопасность всех 3 transpiler'ов и 3 prefix/postfix патчей в `Source/VisualModsCompatibility.cs` (включая `pack == null` / fallback на `pack.RootDir`, область действия `IsInsideDir`, отсутствие исключений при отключённом компоненте).
- Отсутствие конфликтов `LoadFolders.xml` (никаких двойных сборок, корректное разделение `1.6`/`1.7`/`IsoRim`).
- Отсутствие файлов `Weathering` (`jongsh.weathering` / `3850358035`) внутри git-репозитория.
- Качество и плейсхолдеры (`{0}`, `{1}`, `{2}`) новых русских XML-файлов.

## Разрешённые пути записи

- `Tools/Build/CodexV025VisualModsIntegrationAudit/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexV025VisualModsIntegrationAudit.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Components/`, `ThirdParty/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexV025VisualModsIntegrationAudit/REPORT.md` (до ~60 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1`, проверку `LoadFolders.xml` и отсутствия `Weathering` в репозитории.
3. Разбор `Source/VisualModsCompatibility.cs`, паритета 10 русских XML и результатов 4 живых прогонов.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
