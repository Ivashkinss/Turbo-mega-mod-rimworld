# CodexFixPlaytestAuditTail

kind: implement · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexFixPlaytestAuditTail.json`.

## Цель

Закрыть все 5 оставшихся замечаний из `Tools/Build/CodexRecheckPlaytestFixesAndWatchtower/REPORT.md` по итогам проверки `VehicleRaids`, `FactionRansom` и пробы `Company`, пересобрать единую `Assemblies/TurboMegaMod.dll` и прогнать все затронутые наборы тестов на одном итоговом SHA-256.

## Объём доработок

1. **`Source/VehicleRaids.cs` (`TryGetAllPawnsAboard`, `TickVisitMission` ~1678/1688/1698, `ExitNpcVehicleFromMap` ~1001):**
   - Замени молчаливый возврат пустого/неполного списка при сбое reflection в `GetAllPawnsAboard` (~554) на `TryGetAllPawnsAboard(VehiclePawn vehicle, out List<Pawn> aboard)`, возвращающий `false`, если экипаж не удалось надёжно прочитать.
   - В ветке `BoardingToLeave` (включая таймаут `BoardingTimeoutTicks + 600`) и `ExitNpcVehicleFromMap` **запрещено** выставлять `m.phase = VehicleMissionPhase.Completed` или считать машину пустой, если `TryGetAllPawnsAboard` вернул `false` или `aboard.Count > 0`. Проверяй фактических владельцев пешек после `DisembarkAll`; при отказе высадки или неизвестном составе сохраняй миссию активной и повторяй высадку.
   - В `Tests/InGameVehicleRaidProbe.cs` добавь живую пробу на принудительный отказ высадки / сбой чтения экипажа, подтверждающую, что миссия НЕ завершается ложно с пассажирами на борту.
2. **`Source/VehicleRaids.cs` (`EnsureDriverSeated` ~349/433):**
   - В блоке `finally` отката пересадки оберни каждый резервный шаг (`prevOwner.TryAdd`, `TryAddPawn`, `GenSpawn.Spawn`, а также `Find.WorldPawns.PassToWorld` на случай `map == null` и отказа обоих владельцев) в отдельный `try/catch`, чтобы исключение на одном шаге не прерывало остальные резервные пути и пешка гарантированно получила сохраняемого владельца.
   - В `Tests/InGameVehicleRaidProbe.cs` (~346) явно проверь вход в ветку отката уже ПОСЛЕ снятия водителя из прежнего контейнера (подтверди отсутствие слота/снятие до `EnsureDriverSeated` и явный счётчик/флаг сработавшего отката).
3. **`Source/VehicleRaids.cs` (`StockTruckTrunk` ~294/2618/2678):**
   - Если `TryGetCargoCapacity` возвращает `false` (неизвестно или `<= 1`), используй безопасный путь без загрузки дополнительного груза вместо произвольных `500f` кг.
   - Серебро рассчитывай от остатка бюджета (`maxMass - MassUtility.InventoryMass(truck)`) и добавляй внутри того же блока `try`/`unowned`/`finally` с гарантированной уборкой при ошибке.
   - В `Tests/InGameVehicleRaidProbe.cs` проверь низкую/неизвестную вместимость и уборку/ограничение при сбое добавления серебра.
4. **`Source/FactionRansom.cs` (~405/433/495):**
   - Проверяй актуальное состояние освобождения (`pawn.guest != null && pawn.guest.Released && !pawn.Drafted && !pawn.IsPrisonerOfColony`) непосредственно внутри `FactionRansomExitHooks.Prefix`: если освобождение уже отменено до 250-тиковой проверки журнала, немедленно сбрасывай устаревший `pendingFactionExit = false` и не подавляй караван.
   - Передавай контекст конкретной попытки выхода из `Prefix` через `__state` в `Postfix`; в `Postfix` проверяй `!__instance.Spawned` и наличие пешки в мире (`Find.WorldPawns != null && Find.WorldPawns.Contains(__instance)` либо корректный учёт ванильной передачи в `WorldPawns`).
   - В `Tests/InGameFactionRansomProbe.cs` проверь три новых кейса:
     a) отмена освобождения + немедленный `ExitMap` до прохода 250 тиков (караван не глушится, фракция не откатывается ложно);
     b) прерывание работы выхода с последующим возобновлением;
     c) save/load прямо в процессе выхода пешки с карты.
5. **`Tests/InGameCompanyProbe.cs` (~197):**
   - Исправь тест устаревшего заказа на неслотовых клетках так, чтобы у гостя была активная `CompanyRules.GuestJob` с совпадающим `count` (или подготовь/сохрани/загрузи активный старый заказ с совпадающим `count`), доказывая, что `CompanyService.Valid()` отклоняет его именно на проверке слотов 0/1 (`Source/Company.cs:239`), а не раньше на несовпадении работы (`Source/Company.cs:235`).

## Разрешённые пути записи

- `Source/VehicleRaids.cs`, `Source/FactionRansom.cs`, `Source/WorkBuyout.cs`, `Source/WorkContracts.cs`, `Source/Company.cs`
- `Tests/InGameVehicleRaidProbe.cs`, `Tests/InGameFactionRansomProbe.cs`, `Tests/InGameWorkContractProbe.cs`, `Tests/InGameCompanyProbe.cs`
- `Assemblies/TurboMegaMod.dll` (только через `.\Tools\build_assembly.ps1`)
- `Tools/Build/CodexFixPlaytestAuditTail/REPORT.md`, `Tools/Build/CodexWorkerState/CodexFixPlaytestAuditTail.json`, изолированные `TestRuns/`

## Жёсткие запреты и правила

- Не редактируй `Delegation/QUEUE.json`, не делай `git commit` и `git push`, не трогай `StrategicOutpost*`, пользовательские сейвы и настройки.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.
- Перед любым запуском RimWorld проверь `Get-Process RimWorld*`: если игра пользователя уже запущена — немедленно завершись с ACK `state: "error"` («игра запущена»), не убивай чужой процесс. Закрывай только свой тестовый процесс и удаляй `Assemblies/TurboMegaMod.TestProbe.dll` после завершения.
- При провале любой проверки, который не удалось честно устранить в рамках разрешённых файлов, ставь ACK `state: "error"`, чтобы цепочка `afterTask` остановилась.

## Обязательные команды проверки (все на одном итоговом SHA-256)

1. `.\Tools\build_assembly.ps1`
2. `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (ожидается 0 отсутствующих ссылок)
3. `.\Tools\test_component.ps1 -Component VehicleRaid -UseBuiltAssembly`
4. `.\Tools\test_company_reload.ps1`
5. `.\Tools\test_faction_ransom_reload.ps1`
6. `.\Tools\test_work_contract_reload.ps1`
7. `.\Tools\test_live_watchtower.ps1`

В `Tools/Build/CodexFixPlaytestAuditTail/REPORT.md` (до ~60 строк) приведи: вердикт, список изменённых файлов, команды с exit code, пути `TestRuns/`, ключевые поля (`passed`, `checks`, `runtimeErrors`, `unresolvedReferences`, `gpuLost`, единый `SHA256`), подтверждение отсутствия `Assemblies/TurboMegaMod.TestProbe.dll`.
