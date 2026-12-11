# CodexPreReleaseRecheck020

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexPreReleaseRecheck020.json`.

## Цель

Повторно проверить устранение всех `3` блокеров из `Tools/Build/CodexPreReleaseHighRiskAudit020/REPORT.md`, сверить обновлённый полный регресс в `Tools/Build/Release020Regression/REPORT.md` на финальной единой `Assemblies/TurboMegaMod.dll` (`1ac1ae664acf63a9453b156730ffd3f8b977214ac804b1f4f12d07f8e763f780`) и вынести финальный вердикт перед выпуском **v0.20** (`ПРИНЯТЬ` или `ОТКЛОНИТЬ`).

## Что проверить

1. **Блокер #1 (`Source/VehicleRaids.cs`, `Tests/InGameVehicleRaidProbe.cs`):**
   - `VfBridge.ExitNpcVehicleFromMap`: защита на входе (`!createWorldCaravan && (Faction == null || Faction == Faction.OfPlayer)`) и повторная защита перед `ClearAndDestroyContents` / `Destroy`.
   - `TMM_VehicleMissionManager`: `IsMissionOwnedVehicle`, `ReleaseVehicleFromMission`, `EvacuateUnlordedVisitCrew`, `FindVisitMissionForTrader`, `FindMissionForVehicle`, `ResumeDrivingMissionsAfterLoad`, `TickRaidMission`, `TickVisitMission`, `CountLivingCrewAboardAnyVehicle`.
   - `VehicleRaidPatches`: патч на `Vehicles.VehiclePawn.GetGizmos` (fallback на `Pawn.GetGizmos`), вызов `ReleaseVehicleFromMission` в `claim.action`, проверка `IsMissionOwnedVehicle` в `TraderTracker_Goods_Postfix` и `TraderTracker_GiveSoldThingToTrader_Prefix`.
   - Проверить Part 5a+5b (`visitClaimedTruckSafePassed: true`) в `TestRuns/VehicleRaid-FullSet-20261210-014215/VehicleRaidProbe.json` и чистоту `stdout.log`.
2. **Блокер #2 (`Source/FactionRansom.cs`, `Tests/InGameWorkContractProbe.cs`):**
   - `FactionRansomExitHooks.IsPendingExitStillValid` (`Released && !IsPrisonerOfColony`) vs `IsReleasedForExit` (`&& !Drafted`).
   - `FactionRansomLedger.UpdatePendingExit`: `pawn.Drafted` ставит выход на паузу (`return true`), не стирая `pendingFactionExit`, тогда как повторное пленение / снятие `Released` очищает `pendingFactionExit`.
   - `FactionRansomExitHooks.Prefix`: использует `IsPendingExitStillValid`.
   - Проверить все 3 этапа `TestRuns/WorkContract-FullSet-20261210-014552/` (`Result.json`, `DraftReload1Result.json`, `ReloadResult.json`) и `TestRuns/FactionRansom-FullSet-20261210-231011/` (fresh + `PaymentReloadResult.json` + `ReleaseReloadResult.json` + `ReloadResult.json`).
3. **Блокер #3 и тестовая гигиена (`Tools/test_work_contract_reload.ps1`, `Tools/test_faction_ransom_reload.ps1`, `Tools/test_live_prison_restrictions.ps1`, `Tests/InGameWorkContractProbe.cs`, `Tests/InGameFactionRansomProbe.cs`, `Tests/InGamePrisonerRestrictionsProbe.cs`):**
   - Расширенный шаблон `Could not resolve reference to object with loadID` включён в `test_work_contract_reload.ps1` и `test_faction_ransom_reload.ps1`, везде `unresolvedReferences: 0` (включая `reload-stdout.log`).
   - Проверить исправление переноса неразрушимых зданий (`Building_VoidMonolith`) в `InGameFactionRansomProbe.cs`, снятие с лордов в `InGameWorkContractProbe.cs` и строгий `LivePrisonRestrictSummary.json` (`passed: true`, `noDlc: 3/3`).
4. **Сверка доказательств регрессии и состояния дерева:**
   - Сверь `Tools/Build/Release020Regression/REPORT.md` с текущим SHA-256 `Assemblies/TurboMegaMod.dll` (`1ac1ae664acf63a9453b156730ffd3f8b977214ac804b1f4f12d07f8e763f780`), всеми `Summary.json` / `Result.json` / `ReloadResult.json` (включая 4 старых сейва и 2 прогона `Melior`).
   - Повторно запусти:
     `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`) и `git diff --check HEAD` (exit 0).
   - Подтверди отсутствие `Assemblies/TurboMegaMod.TestProbe.dll` и запущенных процессов `RimWorld`.

## Разрешённые пути записи

- `Tools/Build/CodexPreReleaseRecheck020/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexPreReleaseRecheck020.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexPreReleaseRecheck020/REPORT.md` (до ~55 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1`, статус `Assemblies/TurboMegaMod.TestProbe.dll`.
3. Подтверждение по всем 3 закрытым блокерам и полной матрице в `Tools/Build/Release020Regression/REPORT.md` (один SHA-256 `1ac1ae66...`, `unresolvedReferences=0`, 4 старых сейва + `Melior` + `VehicleRaid` Part 5 + `WorkContract` Reload #1/#2 + `FactionRansom` Reload #1/#2/#3 + остальные наборы).
4. Остаточные замечания или список блокеров (если найдутся).
