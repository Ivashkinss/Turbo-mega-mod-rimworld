# FixesRecheck — перепроверка трёх исправлений по твоим отказам

kind: accept (read-only) · assignee: codex · после сброса (вторник), после SaveHygieneFix2-перепроверки; ~2–3%

Antigravity исправил твои P1 (рабочее дерево, не закоммичено). Отчёты: `Tools/Build/GeminiNightChangesFix/REPORT.md`, `GeminiLegendaryFix/REPORT.md`, `GeminiEquipmentApparelFix/REPORT.md`. Твои прошлые отказы: `CodexNightChangesReview`, `CodexLegendaryReview`, `CodexEquipmentApparelReview`.

Для каждого: закрыты ли твои P1, не появилось ли новое. Особо:
1. **Legendary**: `CompLegendaryItem` теперь **уничтожает** «дубликат» в `PostPostMake`/`PostSpawnSetup`, опираясь на `LegendaryRegistry.FindLiveLegendary`. Может ли он уничтожить законный единственный экземпляр (загрузка, предмет в держателе, который поиск не обходит — квест, VF, капсула в полёте, торговец орбиты, мёртвая пешка/труп)? Если да — минимальная правка (например, не уничтожать, а только логировать при `respawningAfterLoad`).
2. **NightChanges**: возврат серебра миссии и откат подготовки — нет ли дюпа при одновременной отмене и сохранении.
3. **EquipmentApparel**: `signatureGearApplied` для старых сейвов уже вынесен в SaveHygieneFix2 — не дублируй.

ПРИНЯТЬ / НЕ ПРИНИМАТЬ по каждому. `Tools/Build/CodexFixesRecheck/REPORT.md`. Код не менять.