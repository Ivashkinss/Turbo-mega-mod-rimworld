# PlaytestPolishIntegration

kind: integrate · assignee: claude (Claude)

Предшественник — `Recheck017InstituteRelay`. Начинай после его ACK `done`.

Вход — `Delegation/PLAYTEST-2026-11-24.md`.

Плейтест п. 1–5, 8, 11–12. Сверь готовые кандидаты Antigravity `PlaytestResearchLayoutCandidate`, `PlaytestFactionIconsCandidate`, `PlaytestEquipmentPanelCandidate`, `PlaytestVFRussianControls`, `PlaytestVFRussianSettings`, `PlaytestVehiclePresentationCandidate` с живым корнем. Учитывай только отчёты с ACK done. Если кандидат ещё не готов или неработоспособен, отметь конкретный пункт, ожидаемый артефакт и состояние вместо признания результата.

Правки: `Defs/ResearchProjectDefs/` и соответствующие ResearchTabDef переводы; `Source/{MainTabWindow_FactionHierarchy,EquipmentSlots}.cs`, `Defs/FactionDefs/Factions_*.xml` только для значков, `Languages/{English,Russian}/Keyed/{FactionHierarchy_Keys,Equipment}.xml`; `Components/VehicleFramework/1.6/Languages/Russian/`; `Defs/VehicleDefs/{Vehicles_TMM,VehicleTurrets_TMM}.xml`; соответствующие существующие `Tests/InGame{FactionHierarchy,Equipment,VehicleFramework,VehicleRaid}Probe.cs`. Без правок бинарников VF и скоростей машин.

Перед применением VF-анимации и автоогня учти `Tools/Build/GeminiPlaytestVFCandidateApiCheck/REPORT.md`, если готов. При расхождении XML с полями DLL проверь фактическое поведение в игре.

Используй подготовленный `Tools/Build/CodexVehiclePresentation`: объединённые 530 ключей и отдельные переводы DefInjected, кривые DefaultTakeoff для обоих винтокрылов и начальное включение автонаведения на новых турелях. Оригинальный патч Antigravity с переключением на VTOL содержит неверную шкалу времени. В VF координата кривой делится на длительность и лежит в пределах 0–1. Флаг `autoTargeting` разрешает переключение, активное состояние задаёт `AutoTarget`. Проверь сохранение ручного выключения при повторном спавне и загрузке.

Раскладка вкладки «Пустошь» и контраст значков подготовлены в `Tools/Build/CodexOvernightPolish`. Вес и уникальность слотов включены в `UniformLoadoutEditor`. Сначала сверяй итог этих задач и бери повторные игровые прогоны при изменении их DLL.

Проверка: фактические экраны мира, иерархии, исследований и снаряжения, перевод VF в RU; полёт/посадка, сохранение экипажа, автоогонь с оператором и переключатель, отсутствие огня по своим. Дай снимки или артефакты игровой проверки и перечень открытых пунктов.

Перед сборкой и запуском проверь, что RimWorld закрыт и нет чужого прогона. Используй `Tools/build_assembly.ps1` и изолированные профили `TestRuns/` со штатными тестовыми скриптами (таймаут до 900 секунд). Приложи команды, профили, SHA256 DLL, все неудачи и повторы, ошибки игры и нерешённые ссылки. Удали временную TestProbe DLL штатным завершением скрипта. Обычная работа в рамках этого задания не даёт поручения на коммит, push или выпуск.

Сдача — `Tools/Build/ClaudePlaytestPolishIntegration/REPORT.md` и ACK по `Delegation/COORDINATION.md`.
