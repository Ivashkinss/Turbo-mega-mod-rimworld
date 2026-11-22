# Промпт 60 для Neon — рейды и визиты фракций на технике (код)

## Порядок ответа (важно)
Заполняй каждый ответ до ~1300 строк (не меньше ~1000, если файлы ещё остались): клади в один ответ столько файлов целиком, сколько влезает, без вступлений, потом жди «дальше». Части называй `60_1`, `60_2`… Над каждым блоком — путь файла.

## Задача 60
В моде есть Vehicle Framework (SmashPhil, MIT, 1.6.2144) и 6 наших машин (твой ответ 52): `TMM_Vehicle_Impala`, `TMM_Vehicle_HunterTruck` (турель `TMM_Turret_HunterLMG`), `TMM_Vehicle_GunnerTechnical` (турель `TMM_Turret_GunnerHMG`), `TMM_Vehicle_CargoHauler`, `TMM_Vehicle_Vertibird`, `TMM_Vehicle_VertibirdEnclave`. Игрок может строить и водить машины, ездить на них караваном. **Фракции технику пока не используют.** Нужно:

1. **Рейд на технике** (`IncidentWorker_TMMVehicleRaid`, `IncidentDef TMM_VehicleRaid`): враждебная фракция с машинами в расширении `FactionVehiclesExtension` (`DefModExtension` на `FactionDef`: список `vehicles` с весами, `minPoints`, `maxVehicles`) приезжает 1–2 машинами с края карты.
   - Машина спавнится у края с экипажем внутри (водитель + стрелок турели + пассажиры), едет к точке сбора на расстоянии ~25–40 клеток от колонии, экипаж высаживается и начинает обычный штурм (`LordJob_AssaultColony`). Стрелок турели остаётся в машине и стреляет (если у VF это доступно ИИ; если нет — тоже высаживается, пометь `// CHECK VF`).
   - Очки рейда: стоимость машины (её `MarketValue` × коэффициент) вычитается из очков пешек, чтобы рейд не стал сильнее обычного. Порог: не раньше 60-го дня игры и не меньше `minPoints`.
   - Уничтоженная машина остаётся обломком (VF сам), брошенная — достаётся игроку как трофей (захват — штатно VF, если умеет; иначе пометь).
2. **Мирные визиты на технике:** торговый караван дружественной фракции с машинами в расширении иногда приезжает на грузовике (`TMM_Vehicle_CargoHauler`) — груз торговца в багажнике, при отъезде уезжает на нём. Если сложно корректно — сделай только рейды и опиши, что мешает.
3. **Какие фракции** (патчи `Patches/FactionVehicles.xml` с `PatchOperationAddModExtension`):
   - Стрелки (`TMM_GunnersFaction`) — техничка (вес 3), пикап (1); рейды.
   - Минитмены и охотники (`TMM_MinutemenHuntersFaction`) — пикап, грузовик; только визиты (они дружелюбны).
   - Анклав (`TMM_EnclaveFaction`) — винтокрыл Анклава. Пока полёт винтокрылов в 1.7 не проверен, в рейдах они не участвуют: впиши их в расширение закомментированными.
   - Дикие супермутанты (`TMM_WildMutantsFaction`) — техничка (1).
4. **Без VF — ничего не ломается:** весь код через reflection или в отдельном классе с проверкой `ModsConfig`/типа `Vehicles.VehiclePawn`; патчи `MayRequire`/проверка наличия. Компонент VF встроен в мод, но код должен пережить его отсутствие.
5. **Локализация** EN и RU (`Languages/*/Keyed/VehicleRaids.xml`, письма рейда/визита).
6. **Проба** `Tests/InGameVehicleRaidProbe.cs` (флаг `-tmm-vehicle-raid-probe`), итераторами по **реальным тикам** (в 1.7 поиск пути асинхронный, синхронный цикл тиков машину не сдвинет): запустить рейд Стрелков на 2000 очков → машина появилась у края с экипажем → доехала (расстояние до колонии уменьшилось) → экипаж высадился и в лорде штурма → суммарные очки ≈ запрошенным. Визит минитменов на грузовике → торговец доступен → уезжает. Сохранение посреди рейда и загрузка — машина, экипаж и лорд на месте.

### Известный API VF (проверен у нас в 1.7)
- `Vehicles.VehicleSpawner.SpawnVehicleRandomized(VehicleDef def, IntVec3 cell, Map map, Faction faction, Rot4? rot, bool autoFill)`
- `Vehicles.VehiclePawn.TryAddPawn(Pawn)`; `vehicle.ignition.Drafted = true`; `vehicle.vehiclePather.StartPath(LocalTargetInfo dest, PathEndMode mode, bool ignoreReservations)`
- `Vehicles.CompFueledTravel.Refuel(float)`; `vehicle.AllPawnsAboard`
- `Vehicles.CaravanHelper.ExitMapAndCreateVehicleCaravan(IEnumerable<Pawn>, Faction, PlanetTile exitFromTile, PlanetTile directionTile, PlanetTile destinationTile, bool sendMessage)`
- Всё остальное из VF помечай `// CHECK VF` — Antigravity сверит по сборке.

### Ограничения
- C# 5 (без `?.`, `$""`, `=>` у членов, `nameof`), .NET 4.7.2, Harmony. Namespace `TurboMegaMod`.
- Не трогай классы VF; только наш код и наши дефы.

### Порядок частей
1. `Source/VehicleRaids.cs` (расширение, инцидент, логика заезда/высадки, визиты)
2. `Defs/IncidentDefs/Incidents_VehicleRaids.xml`, `Patches/FactionVehicles.xml`, `Languages/English/Keyed/VehicleRaids.xml`, `Languages/Russian/Keyed/VehicleRaids.xml`
3. `Tests/InGameVehicleRaidProbe.cs`
В конце — список всех `// CHECK VF` с тем, что именно проверить.
