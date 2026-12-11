# PlaytestVehiclePresentationCandidate

kind: implement · assignee: gemini (Antigravity)

Вход — `Delegation/PLAYTEST-2026-11-24.md`.

Плейтест п. 11–12. Сверь встроенный VF: протокол, активы для взлёта и посадки обеих моделей винтокрыла; настройка автонаведения для бортовых турелей с оператором, переключатель и режим NPC. Предложи минимальный diff к `Defs/VehicleDefs/{Vehicles_TMM,VehicleTurrets_TMM}.xml` для подтверждённых полей. Не имитируй анимацию статическим спавном и не предполагай доступность шейдеров из AssetBundle. Сценарии для Claude: полёт/посадка с экипажем на борту, свои/союзники/враг, включено/выключено, турель без оператора и NPC. Скорости исходные. Для новых вещей свои изображения.

Записывай только в `Tools/Build/GeminiPlaytestVehiclePresentationCandidate/` и свой ACK. Корень проекта, пробные DLL, игровые прогоны и Git под эту задачу не входят. Дай отчёт и приложи кандидаты или таблицу наблюдений в выходной папке. Укажи HEAD и конкретные строки, на которых основаны выводы.

Сдача — `Tools/Build/GeminiPlaytestVehiclePresentationCandidate/REPORT.md` и ACK по `Delegation/COORDINATION.md`.
