# CodexV025VisualModsIntegrationAuditR2

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexV025VisualModsIntegrationAuditR2.json`.

## Цель

Провести повторный аудит R2 пакета **v0.25 (интеграция 4 визуально-атмосферных модов + адаптеры совместимости)** после устранения обоих замечаний из `Tools/Build/CodexV025VisualModsIntegrationAudit/REPORT.md` и вынести однозначный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что исправлено после R1

1. **Замечание #1 — null-безопасность `RiversRoot` и `WavesRoot` (`Source/VisualModsCompatibility.cs`):**
   - При `pack == null` возвращается `riversRoot ?? string.Empty` / `wavesRoot ?? string.Empty` (никогда не выполняется обращение к `pack.RootDir` и не возвращается `null` в `Path.Combine`).
   - При `pack.PackageId == "colonyproject.integrated"` и заданном корне компонента возвращается путь компонента.
   - Для любого чужого ненулевого `pack` сохраняется `pack.RootDir`.
2. **Замечание #2 — привязка поиска и патчей к конкретной встроенной сборке (`Source/VisualModsCompatibility.cs`):**
   - В `ApplyWeatherReimagined`: `WeatherReimagined.Neuigkeiten` и `WeatherReimagined.Erststart` теперь ищутся строго через `wrAssembly.GetType(..., false)` (без глобального `AccessTools.TypeByName`).
   - Добавлен общий helper `IsMethodInAssembly(MethodInfo method, Assembly expectedAssembly)`, проверяющий `method != null && expectedAssembly != null && method.DeclaringType != null && method.DeclaringType.Assembly == expectedAssembly`.
   - Проверка `IsMethodInAssembly` применена перед всеми 6 вызовами `Harmony.Patch` (`ApplyLivingWaters`, `ApplyWaves`, `ApplyQuietWonders`, `ApplyWeatherReimagined`).

## Доказательства на едином `SHA-256` `058513695bb9697c90420987e7920a314f492aa049bb18fad2941a4c6e1f35e3`

- `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`: `checked 3089 references, missing 0`.
- `git diff --check HEAD`: `0`.
- Все **4/4** живых набора прошли с первого раза на одном `SHA-256` (`058513695bb9697c90420987e7920a314f492aa049bb18fad2941a4c6e1f35e3`) с `runtimeErrors=0`, `gpuLost=false`, `localization.passed=true`:
  - `TestRuns/ComponentErrorsSweep-FullSet-20261227-235417` (`24/24`)
  - `TestRuns/Farming-FullSet-20261227-235557` (`124/124`)
  - `TestRuns/Outdoor-FullSet-20261227-235734` (`27/27`)
  - `TestRuns/LiveSaveFixtures-20261227-235917` (`4/4`: `Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`, `unresolvedReferences=0`)
- `Assemblies/TurboMegaMod.TestProbe.dll` отсутствует, процессов `RimWorld` нет.
- Примечание по лицензиям: замечание о подтверждении прав на полное распространение 4 сторонних модов в публичном репо зафиксировано для отдельного решения владельца репозитория (сам `Weathering` `All rights reserved` в репо не включён).

## Разрешённые пути записи

- `Tools/Build/CodexV025VisualModsIntegrationAuditR2/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexV025VisualModsIntegrationAuditR2.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Components/`, `ThirdParty/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexV025VisualModsIntegrationAuditR2/REPORT.md` (до ~50 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1` и `git diff --check HEAD`.
3. Подтверждение закрытия обоих замечаний R1 (`RiversRoot`/`WavesRoot` для `null`/хоста/чужого пакета и `wrAssembly.GetType` + `IsMethodInAssembly` на всех 6 патчах) и сводку по 4 живым наборам.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
