# CodexRecheckPlaytestFixesAndWatchtower

Роль: повторный read-only аудит исправлений всех замечаний `CodexAuditPlaytestFixes` и блокерa сохранения летящего снаряда вышки (`CodexRecheckWatchtowerAndPatrolThreats`) на единой DLL (`assignee: codex`, `kind: accept`).

## Разрешения и границы
- **Только чтение:**
  - `Source/VehicleRaids.cs`
  - `Source/FactionRansom.cs`, `Source/WorkBuyout.cs`, `Source/WorkContracts.cs`
  - `Source/Company.cs`
  - `Source/Watchtower.cs`
  - `Tests/InGameVehicleRaidProbe.cs`, `Tests/InGameFactionRansomProbe.cs`, `Tests/InGameWorkContractProbe.cs`, `Tests/InGameCompanyProbe.cs`, `Tests/InGameWatchtowerProbe.cs`
  - `Tools/Build/PlaytestFixes/REPORT.md`, `Tools/Build/Watchtower/REPORT.md`
  - Допускается read-only запуск `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` и проверка хеша DLL.
- **Запись только в:**
  - `Tools/Build/CodexRecheckPlaytestFixesAndWatchtower/REPORT.md`
  - `Tools/Build/CodexWorkerState/CodexRecheckPlaytestFixesAndWatchtower.json`
- **Запрещено:** менять `Source/`, `Defs/`, `Tests/`, `Delegation/QUEUE.json`, запускать RimWorld или делать git commit/push.

## Что проверить
1. **Транспорт (`Source/VehicleRaids.cs`):**
   - `VfBridge.EnsureDriverSeated` / `FindAvailableDriverHandler` / `HasEnoughOperators`: отказ без снятия пешки при отсутствии доступного слота движения, полный откат владельца (`prevOwner` -> `TryAddPawn` -> спавн рядом) в `finally`, отсутствие ложного `true` при недоступном API VF.
   - `TickVisitMission` (`BoardingToLeave`): проверка результата `ExitNpcVehicleFromMap`, явная высадка и оставление машины при невозможности уехать, подтверждение выхода/пустого транспорта перед `Completed`.
   - `VfBridge.TryGetCargoCapacity` / `StockTruckTrunk`: бюджет `0.80 * capacity` с учётом серебра без завышения пола 50 кг и гарантированная уборка неподтверждённых предметов/разделённых стопок в `finally`.
2. **Выкуп и контракт (`Source/FactionRansom.cs`, `Source/WorkBuyout.cs`, `Source/WorkContracts.cs`):**
   - Одноразовый `pendingFactionExit` в `FactionRansomEntry` / `WorkBuyoutEntry` + `ExposeData`, проверка `slaveFactionInt` до мутаций и дропа груза в `FactionRansoms.Release`.
   - `FactionRansomExitHooks`: захват `__state` в `Prefix`, очистка `pendingFactionExit = false` (при сохранении `released = true`) только после подтверждённого выхода в `Postfix`; явная обработка отмены/возобновления в `FactionRansomLedger.UpdatePendingExit`; повторные `ExitMap` после завершения не срабатывают.
3. **Индивидуальные встречи (`Source/Company.cs`):**
   - Проверка точного совпадения клеток заказа со слотами `0/1` в `CompanyService.Valid` и корректный возврат серебра при отмене старого неслотового заказа.
4. **Сторожевые вышки — сохранение в полёте (`Source/Watchtower.cs`):**
   - `ElevatedFlightContext : IExposable` и `Postfix_Projectile_ExposeData` (`Scribe_Deep.Look(..., "TMM_wtFlight")`), безопасный пропуск для старых сейвов без `TMM_wtFlight`, сохранение `allowedWallCells` и `intendedThing`/`intendedCell` через save/load до подлёта к стене.
5. **Единая DLL и прогоны (`Tools/Build/PlaytestFixes/REPORT.md`, `Tools/Build/Watchtower/REPORT.md`):**
   - Оба отчёта и текущая `Assemblies/TurboMegaMod.dll` имеют `SHA-256: 74032b44f948c2ad4dcc248d7db781680cbf3c1f93f0fbb7401c68c9f616f0c7`, `checked 2977 references, missing 0`, и все 5 наборов зелёные.

## Выход (до 60 строк)
- Вердикт (`ПРИНЯТЬ` / `ПРИНЯТЬ С ОГОВОРКАМИ` / `ОТКЛОНИТЬ`), замечания с `файл:строка` и что не проверялось.
