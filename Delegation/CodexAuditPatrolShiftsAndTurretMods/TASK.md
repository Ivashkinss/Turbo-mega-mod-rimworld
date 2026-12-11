# CodexAuditPatrolShiftsAndTurretMods

Роль: независимый ревьюер опасных зон (`assignee: codex`, `kind: accept`).

## Разрешения и границы
- **Только чтение:** `Source/ColonyPatrol.cs`, `Source/ColonyPatrolUI.cs`, `Source/EquipmentSlots.cs`, `Source/DefenseTurrets.cs`, `Defs/ThingDefs_Buildings/Buildings_DefenseTurrets.xml`, `Tools/Build/PatrolShifts/REPORT.md`, `Tools/Build/DefenseTurrets/REPORT.md`. Допускается read-only запуск `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll`.
- **Запись только в:**
  - `Tools/Build/CodexAuditPatrolShiftsAndTurretMods/REPORT.md`
  - `Tools/Build/CodexWorkerState/CodexAuditPatrolShiftsAndTurretMods.json`
- **Запрещено:** менять `Source/`, `Defs/`, `Delegation/QUEUE.json`, запускать RimWorld или делать git commit/push.

## Что проверить
1. **Смены патрулирования (`Source/ColonyPatrol.cs`, `Source/ColonyPatrolUI.cs`):**
   - Корректность `Scribe_Values` (`shiftStartHour=0`, `shiftEndHour=24`, `allowDuringAnything=true`) и `NormalizeShift()` на сохранениях `0.18`/`0.19`.
   - Границы `IsHourInShift` (переход через полночь `18..6`, `0..24`), `IsWithinShift` (`Sleep`/`Joy`, `Work`-only), `JobCondition.Succeeded` в `JobDriver_ColonyPatrol`.
2. **Оружейные модули турелей (`Source/EquipmentSlots.cs`, `Source/DefenseTurrets.cs`):**
   - Безопасность `Postfix_Pawn_PostApplyDamage` для ветки `Building_TurretGun` и отсутствие регрессии/дублирования срабатываний в `s_currentScope` и `s_applyingModDamage`.
   - Потребление и возврат модулей (`CompWeaponMods.InstallMod` / `RemoveMod`), возврат при `DestroyMode.Deconstruct` в `CompTurretModGizmo.PostDestroy` (нет ли дюпа или потери предмета, если клетка занята/нет карты), null/destroyed-проверки.
3. **Сверка отчётов:** убедиться, что `Tools/Build/PatrolShifts/REPORT.md` и `Tools/Build/DefenseTurrets/REPORT.md` соответствуют коду и текущей DLL (`SHA-256: 270c5b891e3e7cbcfe902b4ec20eca57066bd461e1028fb519e0ed3b07cc9a14`).

## Выход (до 60 строк)
- Вердикт: `ПРИНЯТЬ` / `ПРИНЯТЬ С ОГОВОРКАМИ` / `ОТКЛОНИТЬ`.
- Найденные проблемы с точными `файл:строка` и конкретной правкой (если есть).
- Что не проверялось (например, живой UI-клик по gizmo и этап 2 вышек).
