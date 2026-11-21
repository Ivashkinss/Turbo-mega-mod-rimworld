# SaveHygieneRecheck — повторная приёмка гигиены сохранений после SaveHygieneFix

kind: accept (read-only) · assignee: codex · запускать после сброса лимита (вторник 24.11)

Ты ранее отклонил SaveHygiene (`Tools/Build/CodexVehiclesSaveHygieneReview/REPORT.md`). Antigravity применил патч Claude, но **отступил от него**: см. `Tools/Build/GeminiSaveHygieneFix/REPORT.md` и `Source/SaveHygiene.cs` (не закоммичено, рабочее дерево).
- Связь всё ещё снимается, если другая пешка не заспавнена, без `holdingOwner`/`ParentHolder` и не в `WorldPawns` (патч Claude в этом случае только писал в DevMode-лог), а также при `Destroyed` вне собранного набора (патч: только `Destroyed && !Dead`).
- `CleanRelationshipRecords` остался, с той же проверкой держателей.
- Добавлен тест VF: супруг-пассажир в машине, связь переживает сохранение.

## Ответь
1. Безопасна ли эта версия: может ли она снять связь пешки, которая на самом деле сохраняется (караван, аванпост, транспортник, квест, VF, мир)? Конкретный сценарий, если да.
2. Решение: ПРИНЯТЬ / НЕ ПРИНИМАТЬ; если нет — минимальная правка (дифф до 30 строк).
3. Кратко: HeroRegistry `appearanceApplied`/`lastAutoName` — нет ли потери имени/внешности на старых сохранениях.

Сдача: `Tools/Build/CodexSaveHygieneRecheck/REPORT.md`, до ~1–2% лимита. Код не менять.