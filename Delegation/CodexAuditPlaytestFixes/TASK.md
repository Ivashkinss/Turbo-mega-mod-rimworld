# CodexAuditPlaytestFixes

Роль: read-only аудит 3 плейтест-исправлений на единой DLL (`assignee: codex`, `kind: accept`, повышенный риск: `Pawn.ExitMap`/Harmony/`WorldPawns`, освобождение рабов, Scribe/save-reload и reflection-мост к Vehicle Framework).

## Разрешения и границы
- **Только чтение:**
  - `Source/FactionRansom.cs`
  - `Source/WorkContracts.cs`
  - `Source/VehicleRaids.cs`
  - `Source/Company.cs`, `Source/CompanyMenus.cs`, `Source/ComplexManagement.cs`, `Source/ServiceReadiness.cs`
  - `Defs/Complex/Company.xml`
  - `Tests/InGameFactionRansomProbe.cs`, `Tests/InGameVehicleRaidProbe.cs`, `Tests/InGameCompanyProbe.cs`
  - `Tools/Build/PlaytestFixes/REPORT.md`
  - Допускается read-only запуск `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` и проверка хеша DLL.
- **Запись только в:**
  - `Tools/Build/CodexAuditPlaytestFixes/REPORT.md`
  - `Tools/Build/CodexWorkerState/CodexAuditPlaytestFixes.json`
- **Запрещено:** менять `Source/`, `Defs/`, `Tests/`, `Delegation/QUEUE.json`, запускать RimWorld или делать git commit/push.

## Что проверить
1. **Выкуп и контракт враждебных рабов (`Source/FactionRansom.cs`, `Source/WorkContracts.cs`):**
   - `FactionRansoms.Release`: корректность `GenGuest.SlaveRelease` и `slaveFactionInt`, отсутствие немедленной враждебности и потери личного инвентаря до выхода с карты.
   - `FactionRansomExitHooks` (патч `Verse.Pawn.ExitMap(bool, Rot4)`): `allowedToJoinOrCreateCaravan = false` в Prefix, восстановление `originalFaction` в Postfix уже при `!__instance.Spawned && !__instance.Dead`, очистка `Released = false` / `Guest`, идемпотентность и отсутствие утечки при повторном `ExitMap` или отмене.
   - `WorkContracts.Complete`: единое поведение для враждебной `originalFaction` с возвратом фракции в `WorldPawns` через `ExitMap`.
2. **Транспортные караваны/рейды (`Source/VehicleRaids.cs`):**
   - `VfBridge`: reflection-сигнатуры `CargoCapacity` / `GetStatValue`, `HasEnoughOperators`, `TryAddPawn(Pawn, VehicleRoleHandler)`, `GenGridVehicles.Walkable`, `VehicleReachability.CanReachVehicle` и безопасные fallback'и.
   - `StockTruckTrunk`: ограничение массы `<= 0.80 * CargoCapacity`, отсутствие утечек `Pawn`/предметов при `DiscardUnused` / `Destroy`.
   - `TMM_VehicleMissionManager`: отсутствие спама `VF_NotEnoughToOperate` (проверки `EnsureDriverSeated` перед `SetDrafted`), пеший fallback к колонии при застое у края карты, безопасный отъезд без водителя (`BoardingTimeoutTicks`).
3. **Индивидуальные встречи и рабы на самовыкупе (`Source/Company.cs`, `CompanyMenus.cs`, `ComplexManagement.cs`, `ServiceReadiness.cs`, `Defs/Complex/Company.xml`):**
   - Требование арендованной гостевой двухместной кровати (`SleepingSlotsCount >= 2`) в закрытой комнате, позиционирование на слотах `0/1` (`LayingInBed` + сон), отсутствие проверки `Awake()` в `ActiveParticipant`.
   - Участие рабов (`disabledForSlaves=false`, вкладка «Работа» + стойка) с уважением `ComplexWorkMode.ColonyOnly`, цена `>= 150 * percent / 100`, расчёт и 100% зачёт в `WorkBuyouts`, обратная совместимость Scribe/save-reload.
4. **Единая DLL и отчёт (`Tools/Build/PlaytestFixes/REPORT.md`):**
   - Совпадение отчёта с `Assemblies/TurboMegaMod.dll` (`SHA-256: 21b7e30f1db972b193100cabdb9ecf22862ca5532b5ed5e1626676684f5d65dc`, `missing 0`), отсутствие реальных пробелов в покрытии.

## Выход (до 60 строк)
- Вердикт (`ПРИНЯТЬ` / `ПРИНЯТЬ С ОГОВОРКАМИ` / `ОТКЛОНИТЬ`), замечания с `файл:строка` и что не проверялось.
