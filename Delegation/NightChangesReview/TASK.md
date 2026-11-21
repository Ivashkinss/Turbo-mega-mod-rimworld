# NightChangesReview — приёмка ночных правок Claude 21.11 (только чтение)

kind: accept · assignee: codex

Правки Claude, вошедшие в 0.13–0.15 без ревью:
1. `Source/OutpostCaravanLogistics.cs` (`StartCaravan`, `PickSilverCarrier`, `RollbackSilverPrepJournal`): серебро миссии больше не собирается ванильным сбором каравана, а **сразу кладётся в инвентарь носильщика** (ванильный сбор терял защищённые от слияния стопки). Откат возвращает стопки на исходную клетку.
2. `Source/StrategicOutpost.cs` `AddPawnFromCaravan(..., bool requireMobileCarrier)`: при основании аванпоста проверка «в караване должен остаться ходячий носильщик» отключена (`StrategicOutpostCaravanUtility.FoundOutpostFromCaravan`).
3. `Source/StoryPayment.cs`: `ExecuteSplitOff` восстанавливает счётчик исходного стека при исключении; откат кладёт вещь сначала `ThingPlaceMode.Direct` на исходную клетку; неразмещаемое уходит в `Source/StoryPaymentLimbo.cs` (сохраняемый держатель мира, раз в 2500 тиков выкладывает на домашнюю карту).
4. `Source/UsefulMarksSaveHygiene.cs`: перед сохранением чистит словари встроенного Useful Marks от уничтоженных/отброшенных пешек.
5. `Source/StoryPawnTransfer.cs`: `Rollback` помечается выполненным только при успехе; `FinalizeTransfer` защищён try/catch.

## Проверить (только P1)
- (1) Может ли серебро задвоиться или пропасть: отказ формирования после переноса в инвентарь, отмена до выхода, носильщик из `stayPawns`, перегруз массы.
- (2) Не позволяет ли отключение проверки потерять пешек/груз при основании (животные, лежачие).
- (3) Безопасность `stackCount` restore (не создаёт ли вещи из ничего), Limbo: сохранение/загрузка, бесконечные попытки, вещи без карты.
- (4) Не удаляет ли метки живых пешек (критерий `Discarded || Destroyed`).
- (5) Повторный вызов `Rollback` после частичного отката.

**Только чтение. Игру и сборку не запускать.** Cecil — `Tools/cecil_methods.ps1`. Бюджет ~2%. Вердикт и находки с файл:строка, сценарием и минимальной правкой.
Отчёт: `Tools/Build/CodexNightChangesReview/REPORT.md`. Ack: `Tools/Build/CodexWorkerState/NightChangesReview.json`.