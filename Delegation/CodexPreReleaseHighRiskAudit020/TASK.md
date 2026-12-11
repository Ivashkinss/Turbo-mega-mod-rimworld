# CodexPreReleaseHighRiskAudit020

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexPreReleaseHighRiskAudit020.json`.

## Цель

Провести финальный независимый аудит опасных зон перед выпуском **v0.20** и вынести однозначный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` со списком конкретных блокеров `файл:строка`).

## Что проверить

1. **Состояние рабочего дерева и чистый diff:**
   - Проверь `git status --short` и `git diff` по всем изменённым и новым файлам опасных зон:
     - `Source/VehicleRaids.cs`
     - `Source/FactionRansom.cs`, `Source/WorkBuyout.cs`, `Source/WorkContracts.cs`
     - `Source/Company.cs`, `Source/CompanyMenus.cs`, `Source/ComplexManagement.cs`, `Source/ServiceReadiness.cs`
     - `Source/Watchtower.cs`, `Source/WallSpotlight.cs`, `Source/DefenseTurrets.cs`
     - `Source/ColonyPatrol.cs`, `Source/ColonyPatrolUI.cs`
     - `Source/EquipmentSlots.cs`, `Source/MainTabWindow_GearReference.cs`, `Source/FactionApparel.cs`
   - Проверь отсутствие тестовых хуков/читов, срабатывающих вне тестового режима флагов командной строки, отсутствие утечек отладочного кода и чистоту каталогов (нет лишних `.dll` кроме `Assemblies/TurboMegaMod.dll`, нет `TurboMegaMod.TestProbe.dll`, в пользовательских директориях нет мусора).
2. **Опасные зоны:**
   - Жизненный цикл пешек, `WorldPawns`, откаты владения и посадки/высадки в транспорт;
   - `Scribe` сохранение/загрузка, переносимость мигрированных/устаревших сейвов и отсутствие висячих ссылок;
   - Безопасность всех патчей `Harmony` (изоляция `__state`, отсутствие побочных эффектов для ванильных фракций/караванов/пешек);
   - Атомарность груза, серебра и отмен заказов/выкупов.
3. **Сверка доказательств регрессии:**
   - Сверь `Tools/Build/Release020Regression/REPORT.md` с текущим SHA-256 `Assemblies/TurboMegaMod.dll`: все обязательные тесты (включая 4 старых сохранения и `Melior` story) зелёные на **одном и том же** итоговом SHA-256 (`2bc0e093c0afc0153f9fa04708991c1cf73c477aedf33e7d0f1611a0fd1b8be9`).
   - Повторно запусти статическую проверку:
     `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`).

## Разрешённые пути записи

- `Tools/Build/CodexPreReleaseHighRiskAudit020/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexPreReleaseHighRiskAudit020.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push` — после вердикта `ПРИНЯТЬ` обновление версии до `0.20`, коммит, `push` и `./Tools/publish_release_branch.ps1 -Version 0.20 -Push` выполнит Antigravity / пользователь.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexPreReleaseHighRiskAudit020/REPORT.md` (до ~60 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1`, статус `Assemblies/TurboMegaMod.TestProbe.dll` (`отсутствует`).
3. Подтверждение по `Tools/Build/Release020Regression/REPORT.md` (совпадение SHA-256, зелёные прогоны и 4 старых сейва).
4. При `ОТКЛОНИТЬ` — точный список находок с `файл:строка` и требуемым исправлением; при `ПРИНЯТЬ` — краткая сводка проверенных опасных зон и остаточных оговорок (если есть).
