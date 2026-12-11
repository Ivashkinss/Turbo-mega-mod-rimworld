# ReleaseRegressionMeleeReload

kind: integrate · assignee: claude

После ACK CodexCaravanArrivalMerge и только при свободной игре собери изолированный кандидат с актуальным составом полировки и Source/BoundPawnTextureCompatibility.cs из Tools/Build/CodexBoundPawnCompatibility. Сам поиск текстуры уже проверен для восьми телосложений. Здесь нужен настоящий игровой эпизод с верёвкой и продолжение анимации после повторной загрузки FactionEvents. Исходный профиль 091026 описан в Tools/Build/ClaudeRelease017Regression/REPORT.md. Повтори сценарий на копии сохранения и проверь, сохраняется ли отдельная ошибка «bad job: AttackMelee». Если повторяется, установи причину и исправь её с проверкой штатной рукопашной анимации. Не подавляй ошибки журналом и не заменяй игровой сценарий проверкой файла. Если исходный случай зависит от карты, оставь контроль воспроизводимым отдельной фикстурой.

Приложи хеш DLL, идентификаторы прогонов и отчёт по пути Tools/Build/ClaudeReleaseRegressionMeleeReload/REPORT.md. Не меняй пользовательские сейвы и установленную сборку. Сдача по ACK, публикация после отдельной приёмки.

В новую сборку включи изменение Retire из Tools/Build/CodexCaravanArrivalMerge/Source/WorldTraffic.cs и сохрани остальную логику WorldTraffic. Для итоговой проверки возьми усиленную пробу доставки и две свежие пробы Claude по FriendlyVisit и WorldTraffic.
