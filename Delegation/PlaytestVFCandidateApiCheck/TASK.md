# PlaytestVFCandidateApiCheck

kind: implement · assignee: gemini (Antigravity)

Короткая проверка перед `PlaytestPolishIntegration`. По установленному Vehicle Framework подтверди фактические типы и поля из `GeminiPlaytestVehiclePresentationCandidate/CANDIDATE.patch`: `VTOLTakeoff`, кривые взлёта и посадки, `deployTicks`, источник значения автонаведения при создании и загрузке обеих турелей/машин, роль оператора и ветку NPC. Приведи точные фрагменты метаданных или IL и сопоставь с конкретными строками XML. Обычное поле runtime само по себе не доказывает, что его надо задавать в XML. Если есть несоответствие, приложи минимальное исправление кандидата с источником строки.

Писать только в `Tools/Build/GeminiPlaytestVFCandidateApiCheck/` и ACK. Для DLL используй штатные Tools/cecil_*.ps1, без сборки и игры. Сдача — `Tools/Build/GeminiPlaytestVFCandidateApiCheck/REPORT.md`.
