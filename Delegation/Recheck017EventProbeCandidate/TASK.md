# Recheck017EventProbeCandidate

kind: implement · assignee: gemini (Antigravity)

Вход — `Tools/Build/CodexFinalRecheck017/REPORT.md`.

FinalRecheck017 п. 4, только сценарии для `InGameFactionEventsProbe.cs`. Подготовь кейсы отказа второго списания, исключения серебра миссий и неудачной награды с проверкой владельцев и сохранения, а также штатных ограничителей `CanFireNow(forced: false)`. Предложи тестовый diff либо список точек отказа и полей результата, пригодный для Claude без переделки production-кода.

Записывай только в `Tools/Build/GeminiRecheck017EventProbeCandidate/` и свой ACK. Корень проекта, пробные DLL, игровые прогоны и Git под эту задачу не входят. Дай отчёт и приложи кандидаты или таблицу наблюдений в выходной папке. Укажи HEAD и конкретные строки, на которых основаны выводы.

Сдача — `Tools/Build/GeminiRecheck017EventProbeCandidate/REPORT.md` и ACK по `Delegation/COORDINATION.md`.
