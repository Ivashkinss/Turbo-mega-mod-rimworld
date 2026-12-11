# Recheck017PawnPersistence

kind: integrate · assignee: claude (Claude)

Предшественник — `PlaytestVehicleReturn`. Начинай после его ACK `done`.

Вход — `Tools/Build/CodexFinalRecheck017/REPORT.md`.

FinalRecheck017 п. 2 и 5. У отката пешки один владелец удаления handle. После отказа PassToWorld между деспавном и возвратом незакреплённая пешка имеет одного сохраняемого владельца до передачи. Убери эвристику «нет типичного владельца значит не сохранится» из SaveHygiene. Подтверди сохранение пешек в ванильном `GameComponent_Anomaly.metalHellPawns` и сохранность журналов/связей; исходный сбой StoryEngine чини в месте создания ссылки, если нужен дополнительный путь.

Правки: `Source/StoryPawnTransfer.cs`, `Source/SaveHygiene.cs`, `Source/SparkStory.cs` только для первопричины ссылки и `Tests/InGame{StoryStages,StoryHotel,StoryEngine}Probe.cs`.

Проверка: отказ у единственного handle и среди нескольких, save/reload перед повтором, успешный повтор ровно один раз, восстановление соседнего отката. Для SaveHygiene нужен игровой сценарий со spouse/journal и подтверждённым Deep-держателем Anomaly, плюс воспроизведение старой битой ссылки StoryEngine. Наличие Anomaly в игре само по себе ничего не засчитывает. Недоступный сценарий явно назови непроверенным.

Перед сборкой и запуском проверь, что RimWorld закрыт и нет чужого прогона. Используй `Tools/build_assembly.ps1` и изолированные профили `TestRuns/` со штатными тестовыми скриптами (таймаут до 900 секунд). Приложи команды, профили, SHA256 DLL, все неудачи и повторы, ошибки игры и нерешённые ссылки. Удали временную TestProbe DLL штатным завершением скрипта. Обычная работа в рамках этого задания не даёт поручения на коммит, push или выпуск.

Сдача — `Tools/Build/ClaudeRecheck017PawnPersistence/REPORT.md` и ACK по `Delegation/COORDINATION.md`.
