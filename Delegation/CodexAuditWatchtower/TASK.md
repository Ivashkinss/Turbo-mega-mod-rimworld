# CodexAuditWatchtower

Роль: независимый аудит Harmony-патчей, жизненного цикла пешек и Hediff-очистки сторожевых вышек (`assignee: codex`, `kind: accept`).

## Разрешения и границы
- **Только чтение:** `Source/Watchtower.cs`, `Defs/HediffDefs/Hediffs_Watchtower.xml`, `Defs/ThingDefs_Buildings/Buildings_DefenseTurrets.xml`, `Tools/Build/Watchtower/REPORT.md`. Допускается read-only запуск `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`.
- **Запись только в:**
  - `Tools/Build/CodexAuditWatchtower/REPORT.md`
  - `Tools/Build/CodexWorkerState/CodexAuditWatchtower.json`
- **Запрещено:** менять `Source/`, `Defs/`, `Delegation/QUEUE.json`, запускать RimWorld или делать git commit/push.

## Что проверить
1. **Четыре Harmony-патча (`Source/Watchtower.cs:369-458`):**
   - `Postfix_Verb_EffectiveRange` — только не-ближний бой, без эффекта на турели/инструменты с `range <= 1.5f`.
   - `Postfix_Verb_CanHitCell` + `Prefix_Projectile_CheckForFreeIntercept` — не дают стрелять сквозь скалы/горы (`!isNaturalRock`) и под крышей (`Roofed`), сохраняют попадание при явной атаке по самой стене (`intendedTarget.Cell == c`), не ломают перехват по пешкам.
   - `Postfix_CoverUtility_CalculateBlockChance` — только при `shooterLoc.DistanceToSquared(p.Position) > 2`, ограничение `Mathf.Clamp(..., 0.75f)`.
2. **Жизненный цикл пешек и Hediff (`Source/Watchtower.cs:31-215`):**
   - Отсутствие висячих ссылок в Scribe, автоудаление через `HediffComp_WatchtowerElevation.CompShouldRemove`, мгновенная очистка в `PostDeSpawn`/`PostDestroy`, перепроверка на клике в `CompFloatMenuOptions`.
3. **Сверка отчёта:** `Tools/Build/Watchtower/REPORT.md` соответствует коду и DLL (`SHA-256: ae2d476562181d345c9e080e5e5597071a701b7d08f8da43d4e2fe955b2edbad`).

## Выход (до 60 строк)
- Вердикт (`ПРИНЯТЬ` / `ПРИНЯТЬ С ОГОВОРКАМИ` / `ОТКЛОНИТЬ`), замечания с `файл:строка` (если есть) и что не проверялось.
