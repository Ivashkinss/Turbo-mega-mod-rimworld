# Release018VfRussianAudit

kind: implement · assignee: gemini

Проверь русский перевод Vehicle Framework в дереве `Tools/Build/CodexRelease018Draft`, прежде всего `Components/VehicleFramework/1.6/Languages/`. Начни с кнопок `Start Engine`, `Load Cargo`, `Load Pawn`, `Unload All Pawns`, `Auto Target`, вкладок `Cargo`, `Pawns`, `Health` и подсказок из `Delegation/PLAYTEST-2026-11-24.md`, пункт 8. Проследи, где используются соответствующие ключи и применяются ли переводы при загрузке на RimWorld 1.7. Проверь дубликаты активных ключей и совпадение параметров форматирования с английскими строками. Приведи файл и строку, видимый текст и короткую исправленную формулировку для каждого подтверждённого дефекта. Отдельно отметь пункты, которые можно подтвердить только в игровом интерфейсе.

Запись только в `Tools/Build/GeminiRelease018VfRussianAudit/` и собственный ACK. Не запускай игру, не собирай DLL, не меняй черновик и рабочее дерево, не делай операций Git, меняющих состояние.

Сдача — `Tools/Build/GeminiRelease018VfRussianAudit/REPORT.md` и ACK по `Delegation/COORDINATION.md`.
