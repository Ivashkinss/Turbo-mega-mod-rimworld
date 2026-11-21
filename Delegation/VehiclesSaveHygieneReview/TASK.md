# VehiclesSaveHygieneReview — приёмка VF и гигиены сохранений (только чтение)

kind: accept · assignee: codex

Что вышло в 0.15–0.16:
- `Source/SaveHygiene.cs` — перед каждым сохранением снимает семейные связи и записи `RelationshipRecords` с пешками, которых не будет в сохранении (не на карте, не мировые, не в держателях мира).
- Vehicle Framework 1.6.2144 (MIT) встроен компонентом: `Components/VehicleFramework`, записи в `LoadFolders.xml` (v1.6/v1.7, `IfModNotActive="smashphil.vehicleframework"`), `LegacyTextures` вместо AssetBundle, 9 перерисованных значков.
- Первая машина `Defs/VehicleDefs/Vehicles_TMM.xml` (исследование, чертёж, пикап), проба `Tests/InGameVehicleFrameworkProbe.cs`.
- `Source/HeroDef.cs` `HeroAppearance` и `Source/HeroRegistry.cs` `SyncLocalizedNames` — применяются при каждой загрузке.

Прогоны зелёные: VF 211 патчей, 0 ошибок; пикап спавнится, проезжает 18 клеток, сохраняется и загружается; регрессия 23 компонентов и reload.

## Проверить (только P1)
1. `SaveHygiene`: может ли критерий «не сохраняется» ошибочно снять связь с живой пешкой, которая сохраняется иначе (в капсуле на карте мира, в контейнере здания, на аванпосте `StrategicOutpost`, в `StoryPaymentLimbo`, в транспорте VF, у гостя Hospitality)? Безопасен ли `RemoveDirectRelation` и `RelationshipRecord.RemoveReference` через рефлексию?
2. `HeroAppearance.ApplyTo` при каждой загрузке: не перетирает ли то, что игрок поменял сам (парикмахерская Ideology); нужен ли флаг «применено один раз».
3. VF: конфликт с игроком, у которого VF стоит отдельным модом (условия `LoadFolders`), и с нашими пешими караванами (`OutpostCaravanLogistics` + патчи VF на формирование караванов).
4. Пикап: при отсутствии топлива, при уничтожении, при выходе с карты с пассажирами — нет ли потери пешек.

**Только чтение. Игру и сборку не запускать.** Cecil — `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1`. Бюджет ~2%. Вердикт: «ПРИНЯТЬ» / «ПРИНЯТЬ С ПРАВКАМИ» / «НЕ ПРИНИМАТЬ», по каждой находке файл:строка, сценарий и минимальная правка.
Отчёт: `Tools/Build/CodexVehiclesSaveHygieneReview/REPORT.md`. Ack: `Tools/Build/CodexWorkerState/VehiclesSaveHygieneReview.json`.