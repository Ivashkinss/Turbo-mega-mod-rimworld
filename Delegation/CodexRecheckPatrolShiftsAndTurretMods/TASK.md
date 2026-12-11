# CodexRecheckPatrolShiftsAndTurretMods

Роль: повторная приёмка по итогам `CodexAuditPatrolShiftsAndTurretMods` (`assignee: codex`, `kind: accept`).

## Разрешения и границы
- **Только чтение:** `Source/ColonyPatrol.cs`, `Source/EquipmentSlots.cs`, `Source/DefenseTurrets.cs`, `Tools/Build/PatrolShifts/REPORT.md`, `Tools/Build/DefenseTurrets/REPORT.md`, `TestRuns/LiveSaveFixtures-*/Summary.json`. Допускается read-only запуск `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`.
- **Запись только в:**
  - `Tools/Build/CodexRecheckPatrolShiftsAndTurretMods/REPORT.md`
  - `Tools/Build/CodexWorkerState/CodexRecheckPatrolShiftsAndTurretMods.json`
- **Запрещено:** менять `Source/`, `Defs/`, `Delegation/QUEUE.json`, запускать RimWorld или делать git commit/push.

## Что перепроверить (все 5 находок + единая DLL)
1. **Потеря модуля при демонтаже (`Source/DefenseTurrets.cs:112`, `Source/EquipmentSlots.cs:720`):** `PostDestroy` работает и при `previousMap == null`, вызывает `RemoveMod(..., allowLimboFallback: true)` через `StoryPaymentLimbo.Hold`, сохраняет заряды/HP и подтверждён пробой `BlockedDeconstructMovesModToLimbo` + `NoMapDeconstructMovesModToLimbo` + `ReloadLimboRetainsAndDropsModsWithHitPoints`.
2. **Исключение и слияние стопок в `RemoveMod` (`Source/EquipmentSlots.cs:712`, `Source/EquipmentSlots.cs:777`):** `ItemConsumption.RemoveInstalledMod` общий для `CompWeaponMods` и `CompApparelMods`, сверяет `callbackDelivered`, `Spawned`, `holdingOwner` и `resultingThing` в `catch` независимо от флага `placed`.
3. **Преждевременная отметка `applied` (`Source/EquipmentSlots.cs:2543`):** проверка экземпляра `turret`/`turret.gun` и `hasEligibleMod` выполняются ДО установки `s_currentScope.applied = true`.
4. **Меню турели и `CanInstall` (`Source/DefenseTurrets.cs:18`, `Source/EquipmentSlots.cs:599`):** `IsTurretValidForMenu()`, проверка состояния кандидата на клике, привязка к `InstalledModEntry`, null-защиты в `CanInstall`.
5. **Мягкое завершение патруля (`Source/ColonyPatrol.cs:434`, `Source/ColonyPatrol.cs:567`):** `CanPatrolIgnoringSchedule` + проверка маршрута до `!comp.IsWithinShift(pawn)` -> `JobCondition.Succeeded`.
6. **Единая DLL:** оба отчёта (`PatrolShifts/REPORT.md` и `DefenseTurrets/REPORT.md`) ссылаются на текущую `Assemblies/TurboMegaMod.dll` (`SHA-256: c1b74db21641015e78bedd5d749aeb321fa9b92227c2fb3317b31097e0268861`), все 6 прогонов включая `SaveFixtures` 4/4 зелёные.

## Выход (до 60 строк)
- Вердикт (`ПРИНЯТЬ` / `ПРИНЯТЬ С ОГОВОРКАМИ` / `ОТКЛОНИТЬ`), замечания с `файл:строка` (если остались) и что не проверялось.
