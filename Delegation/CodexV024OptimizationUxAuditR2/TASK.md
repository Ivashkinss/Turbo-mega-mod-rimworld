# CodexV024OptimizationUxAuditR2

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexV024OptimizationUxAuditR2.json`.

## Цель

Провести повторный аудит R2 пакета **v0.24 (7 визуальных/UX и производительных улучшений)** после закрытия обоих блокеров и замечания по памяти из `Tools/Build/CodexV024OptimizationUxAudit/REPORT.md`, и вынести однозначный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что исправлено после R1

1. **Блокер #1 — подсчёт низких нужд (`Source/GuestNeedsDialog.cs`):**
   - `problemCount++` перенесён внутрь цикла по отдельным видимым нуждам при `need.CurLevelPercentage < 0.35f` (гость с `0.19` и `0.34` даст `problemCount == 2`, значение `0.35` не учитывается), а `entry.hasProblem` по-прежнему управляет фильтром карточек (`1` карточка на гостя).
   - Построчный инкремент на гостя удалён.
   - Тело `DoWindowContents` (после раннего `Close()`) обёрнуто в `try/finally` с восстановлением `Text.Font`, `Text.Anchor`, `GUI.color`.
2. **Блокер #2 — дублирование бейджа оружия (`Source/Dialog_WatchtowerGuards.cs`):**
   - В левой колонке (под именем) `DrawPrimaryWeaponBadge` теперь вызывается только при включённой работе патрулирования И `duty != null`.
   - В центральной колонке при `!here` бейдж оружия рисуется только при `duty == null` (при `duty != null` выводится `TMM.UiPolish.WatchtowerOtherTower`).
   - Во всех 6 состояниях (`here` / `otherTower` / `unassigned` × `workOn` / `workOff`) бейдж оружия никогда не дублируется.
   - Тело `DoWindowContents` (после раннего `Close()`) обёрнуто в `try/finally` с восстановлением `Text.Font`, `Text.Anchor`, `GUI.color`.
3. **Замечание по памяти (`Source/ComplexReceptionUI.cs`):**
   - Статическая сильная ссылка `cachedNextVisitMap` заменена на `WeakReference cachedNextVisitMapRef`.
   - Сравнение выполняется через `cachedNextVisitMapRef != null && object.ReferenceEquals(cachedNextVisitMapRef.Target, desk.Map)`.

## Доказательства на едином `SHA-256` `7e8387d218d224523c5236c616e95f1e304afb2b4f79035f6f941e3c22098156`

- `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`: `checked 3086 references, missing 0`.
- `UiPolish.xml`: `EN_KEYS=41 RU_KEYS=41 DIFF=0`.
- `git diff --check HEAD`: `0`.
- Изменений схемы `Scribe` и новых производственных патчей `Harmony` нет.
- Все **9/9** живых наборов прошли с первого раза на одном `SHA-256` (`7e8387d218d224523c5236c616e95f1e304afb2b4f79035f6f941e3c22098156`) с `runtimeErrors=0`, `gpuLost=false` (и `unresolvedReferences=0` там, где проверяется):
  - `TestRuns/LiveRecruitmentTerminal` (`fresh 6/6` + `reload 3/3` = `9/9`)
  - `TestRuns/OutpostTab-FullSet-20261227-215613` (`38/38`)
  - `TestRuns/Farming-FullSet-20261227-215749` (`124/124`)
  - `TestRuns/Outdoor-FullSet-20261227-215929` (`27/27`)
  - `TestRuns/ServiceReadiness-FullSet-20261227-220108` (`38/38`)
  - `TestRuns/Restaurant-FullSet-20261227-220248` (`36/36`)
  - `TestRuns/Company-FullSet-20261227-220427` (`100/100`)
  - `TestRuns/LiveGarrisonUx-20261227-220608-589` (`28/28`, `unresolvedReferences=0`)
  - `TestRuns/LiveSaveFixtures-20261227-220707` (`4/4`: `Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`, `unresolvedReferences=0`)
- `Assemblies/TurboMegaMod.TestProbe.dll` отсутствует, процессов `RimWorld` нет.

## Разрешённые пути записи

- `Tools/Build/CodexV024OptimizationUxAuditR2/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexV024OptimizationUxAuditR2.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexV024OptimizationUxAuditR2/REPORT.md` (до ~50 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1`, EN/RU паритет и `git diff --check HEAD`.
3. Подтверждение закрытия обоих блокеров R1, `WeakReference`, `try/finally` в IMGUI и сводку по всем 9 прогонам на едином `SHA-256`.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
