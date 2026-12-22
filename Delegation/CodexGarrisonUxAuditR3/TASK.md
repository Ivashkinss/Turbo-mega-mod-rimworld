# CodexGarrisonUxAuditR3

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexGarrisonUxAuditR3.json`.

## Цель

Проверить исправление единственного блокера и замечания из `Tools/Build/CodexGarrisonUxAuditR2/REPORT.md` поверх `53b23d5` и вынести окончательный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что проверить

1. **Исправления замечаний R2:**
   - **Защита от назначения роли после ареста / недоступной пешке:**
     - `Source/ColonyRoles.cs` (`ColonyRoleGizmo.AssignRoleWithUniformDialog`): проверка `p == null || p.Dead || p.Destroyed || !p.IsFreeColonist || role == null || currentRoles == null`.
     - `Source/Dialog_ColonyRanks.cs` (`DrawRoleDetails`): кнопка «Назначить эту роль» скрыта, если `!pawn.IsFreeColonist || pawn.Dead || pawn.Destroyed`.
     - Проверено в `Tests/InGameGarrisonUxProbe.cs` (`ArrestedPawnBlockedFromRoleAssign`: вызов `AssignRoleWithUniformDialog(prisoner, TMM_Role_doctor)` не создаёт назначение и не меняет приоритеты `Doctor`).
   - **Подпись стартового ранга (индекс 0):**
     - `Source/Dialog_ColonyRanks.cs` (`ColonyRankFormatting.FormatRankRequirements`): при `rankIndex == 0` всегда выводится `TMM.Ranks.RankFirstHint`, даже если в XML у начального ранга есть описательные пороги (`TMM_Role_doctor` rank 0). Проверено в пробе `InitialRankShowsImmediateHint`.
2. **Сверка доказательств и статики на едином SHA `90c7f2492a6953173c6476f9726814b51f3b8eff7e28cb70449b2b259f4a8cf4`:**
   - Все 6 живых наборов на едином `SHA-256` (`90c7f2492a6953173c6476f9726814b51f3b8eff7e28cb70449b2b259f4a8cf4`):
     - `TestRuns/LiveGarrisonUx-20261212-222254-833/Summary.json` (`28/28`)
     - `TestRuns/ColonyRoles-FullSet-20261212-222414/Result.json` (`46/46`)
     - `TestRuns/ColonyRanks-FullSet-20261212-222556/Result.json` (`passed=true`)
     - `TestRuns/LiveWallSpotlight-20261212-222754-958/Summary.json` (`27 + 7`)
     - `TestRuns/LiveWatchtowerGuard-20261212-223040-403/Summary.json` (`11 + 6`)
     - `TestRuns/LiveSaveFixtures-20261212-223237/Summary.json` (`4/4`: `Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`)
   - Проверь `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`), `git diff --check HEAD` (`0`), `0` `TODO art` в `Defs/`, отсутствие `Assemblies/TurboMegaMod.TestProbe.dll` и процессов `RimWorld`.

## Разрешённые пути записи

- `Tools/Build/CodexGarrisonUxAuditR3/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexGarrisonUxAuditR3.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexGarrisonUxAuditR3/REPORT.md` (до ~40 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1` и `git diff --check HEAD`.
3. Подтверждение исправления `IsFreeColonist` / подписи ранга 1 и сверку всех 6 прогонов с единым `SHA-256`.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
