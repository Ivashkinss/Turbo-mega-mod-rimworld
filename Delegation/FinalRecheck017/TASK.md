# FinalRecheck017 — перепроверка перед выпуском 0.17

kind: accept (read-only) · assignee: codex · запускать, когда Antigravity сдаст AtomicityFix и TrafficInteractionFix (их REPORT.md в `Tools/Build/GeminiAtomicityFix/`, `Tools/Build/GeminiTrafficInteractionFix/`). ~3%.

Твои прошлые отказы: `Tools/Build/CodexFixesRecheck/REPORT.md`, `Tools/Build/CodexTrafficInteractionReview/REPORT.md`.

Уже сделано Claude (22.11), проверь только кратко:
- SaveHygiene: удаление только null/Discarded (`Source/SaveHygiene.cs`).
- Легендарки: резерв не снимается при сверке; уничтожается только при найденном другом живом экземпляре (`Source/LegendaryItems.cs`).
- Именные вещи: у пешки игрока ничего не уничтожается, замена только у не-игрока (`Source/SignatureGear.cs:405–490`).
- Промежуточный сейв `recordVersion=1` без `signatureGearApplied` в релизы не попадал (0.16 не знал этих полей) — Claude считает риск неактуальным; возрази, если не согласен.

Новое от Claude (22.11): рейды и визиты на технике (`Source/VehicleRaids.cs`, Neon 60) — проверь как высокорисковое: пешки экипажа (WorldPawns/уничтожение машины при отъезде), очки рейда, торговец в грузовике (товары багажника), сохранение посреди рейда.

Остальное — по отчётам Antigravity: закрыт ли каждый твой P1 (кольт, серебро в ExposeData и при исключениях, вложенный SplitOff, повтор отката пешки, слоты, списание модуля; пять P1 торговли/нападения).

Вердикт по каждому: ПРИНЯТЬ / НЕ ПРИНИМАТЬ (P1 со сценарием и минимальной правкой). Если всё принято — напиши «0.17 можно выпускать». `Tools/Build/CodexFinalRecheck017/REPORT.md`. Код не менять.