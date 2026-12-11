# OvernightModSummaryException

kind: implement · assignee: gemini

Antigravity, Hydrogen на среднем уровне. Найди причину исключения с повторяющимся ключом при отрисовке окна сводки модов. Вход — профиль `Tools/Build/ClaudeReleaseFinalRegression/Game/Mods/TurboMegaMod/TestRuns/FactionHierarchy-Integrated-20261127-232202` и чистый повтор `FactionHierarchy-Integrated-20261127-232430`. Сопоставь журналы вокруг `Verse.ColoredText.Resolve`, `Verse.ModSummaryWindow.DrawContents` и длинного события. Если доступно, проверь локальный IL нужных методов на конкретной сборке RimWorld. Отдели проверенную причину от гипотезы. Предложи короткий следующий диагностический шаг с условием, по которому он различит предположения. Лимит 25 минут. При нехватке данных сохрани частичный результат.

Запись только в `Tools/Build/GeminiOvernightModSummaryException/` и собственный ACK. Игру не запускай, код мода, DLL и профили не изменяй. Сдача — `REPORT.md`. После отчёта перейди к следующей готовой задаче ночного плана, если она есть.
