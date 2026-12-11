# CodexRecheckWatchtowerAndPatrolThreats

Роль: объединённый read-only аудит исправлений сторожевых вышек и Этапа C патрулей на единой DLL (`assignee: codex`, `kind: accept`).

## Разрешения и границы
- **Только чтение:** `Source/Watchtower.cs`, `Source/ColonyPatrol.cs`, `Source/ColonyPatrolUI.cs`, `Defs/ThingDefs_Buildings/Buildings_DefenseTurrets.xml`, `Tools/Build/Watchtower/REPORT.md`, `Tools/Build/PatrolThreats/REPORT.md`. Допускается read-only запуск `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`.
- **Запись только в:**
  - `Tools/Build/CodexRecheckWatchtowerAndPatrolThreats/REPORT.md`
  - `Tools/Build/CodexWorkerState/CodexRecheckWatchtowerAndPatrolThreats.json`
- **Запрещено:** менять `Source/`, `Defs/`, `Delegation/QUEUE.json`, запускать RimWorld или делать git commit/push.

## Что проверить
1. **Повторная проверка 4 замечаний вышек (`Source/Watchtower.cs`, `Buildings_DefenseTurrets.xml`):**
   - Траектория полёта фиксируется на запуске (`Postfix_Projectile_Launch` + `ConditionalWeakTable`) с шагом `0.2f` и лимитом стен, а `Postfix_Projectile_CanHit` отключает перехват только для разрешённых стен `Building` (пешки, скалы, крыши, прямая цель сохраняются).
   - `Standable` + `pathCost 45` на вышках и проверка `IsColonistPlayerControlled` на клике в `CompFloatMenuOptions`.
   - `Postfix_CoverUtility_CalculateBlockChance` проверяет `p.Map == map` и не снижает укрытие `>= 0.75f`.
2. **Патруль Этап C (`Source/ColonyPatrol.cs`, `Source/ColonyPatrolUI.cs`):**
   - Scribe-дефолт `PatrolThreatMode.Engage` для старых сейвов, уважение `HostilityResponseMode.Ignore` и смен/сна, корректность `AttackStatic`/`AttackMelee`/`FleeUtility.FleeJob` с возвратом на маршрут (`expiryInterval` + `checkOverrideOnExpire`).
3. **Единая DLL:** оба отчёта совпадают с текущей `Assemblies/TurboMegaMod.dll` (`SHA-256: 355281df0aaec31806203a0b8c2a915423050935ef1b89f8a05243b009bf7134`).

## Выход (до 60 строк)
- Вердикт (`ПРИНЯТЬ` / `ПРИНЯТЬ С ОГОВОРКАМИ` / `ОТКЛОНИТЬ`), замечания с `файл:строка` и что не проверялось.
