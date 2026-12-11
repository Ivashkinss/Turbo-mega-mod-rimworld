# CodexLegendaryReservation

kind: implement · assignee: codex

FinalRecheck017 п. 1. Исправить отдельно от отката Кольта и слотов резерв уникального предмета. Зафиксируй созданный экземпляр до появления второго, сохраняй резерв только после подтверждённого владельца, сохраняй исходный ID при скрытом держателе и при загрузке. SpawnSetup регистрирует и диагностирует. Уничтожается только отклонённый новый экземпляр.

Разрешена запись в `Tools/Build/CodexLegendaryReservation/` и ACK. Результат — `CANDIDATE.patch` для `Source/LegendaryItems.cs` и `Tests/InGameLegendaryProbe.cs` плюс `REPORT.md`. Регистрацию, перенос и снятие резерва проверять статически. Встраивание и игровые прогоны на общем корне — `Recheck017ItemOwnership` у Claude.
