# TrafficAttackGuardRetry

kind: run · assignee: codex

Первый прогон `WorldTrafficInteraction-Integrated-20261128-011235` прошёл случай без свободной клетки и остановился при подготовке перемирия. `SetRelationDirect` отклонил фракцию с goodwill. Используй пробу `Tools/Build/CodexTrafficAttackGuardRetry/Tests/InGameWorldTrafficInteractionProbe.cs`, которая сохраняет обе стороны отношений и восстанавливает их в `finally`. Сценарий по-прежнему получает перемирие через `AcquireTruceLease`. Запусти свежую игру и штатную загрузку на DLL 03E751B1. Убедись, что оба запрета и исходные ограничения на пешек, груз и отношения соблюдены. Сохранить `REPORT.md` и ACK. Рабочее дерево и публичную сборку не менять.
