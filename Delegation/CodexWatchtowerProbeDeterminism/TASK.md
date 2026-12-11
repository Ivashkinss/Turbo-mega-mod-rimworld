# CodexWatchtowerProbeDeterminism

kind: implement · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. ACK: `Tools/Build/CodexWorkerState/CodexWatchtowerProbeDeterminism.json`.

## Контекст

`CodexFixPlaytestAuditTail` закрыл все пять замечаний (VehicleRaid, FactionRansom ×3 reload, Company, WorkContract — зелёные на DLL `e2b18d22…`), Antigravity этот результат принимает. Цепочку остановила только нестабильная проба вышек `Tools/test_live_watchtower.ps1` (см. раздел «Оставшийся блокер» в `Tools/Build/CodexFixPlaytestAuditTail/REPORT.md`, профили `TestRuns/CodexAuditTail-Watchtower-previous-*`).

Гипотезы Antigravity (проверь, не принимай на веру):

1. **Reload, `Tests/InGameWatchtowerProbe.cs:538–558`.** Ванильный снаряд решает попадание/промах при выстреле. Сохранённый снаряд мог быть промахом и уйти в клетку рядом с целью. Тогда «цель потеряла HP» — неверный критерий. Детерминированный критерий для сохранённого снаряда: найти именно восстановленный снаряд с `HasElevatedFlight`, отслеживать его до уничтожения, подтвердить, что он пролетел линию стены `x = 46` (позиция > 46.5 или попадание за стеной) и HP всех сегментов стены не изменилось. Попадание в цель — отдельная проверка: только если `usedTarget == intendedTarget` у восстановленного снаряда, либо через повторный выстрел с принудительным попаданием.
2. **Fresh, `Tests/InGameWatchtowerProbe.cs:213–235`.** Сравнение точности и прицеливания вышки с отдельной «наземной» пешкой зависит от случайных черт и навыков. Сравнивай одну и ту же пешку на вышке и на земле или обнули черты/навыки у обеих пешек перед замером.
3. **Fresh, HP стены.** Стена может получать урон от посторонних выстрелов (враг отвечает огнём, другие пешки стреляют). Изолируй выстрел пробы: враг без оружия или в режиме ожидания без ответного огня, других стрелков не задрафчивать.
4. **`NullReferenceException` при тике `Trispike`** в свежем журнале первой попытки. Определи источник (генерация врага с этим оружием/постройкой или код мода). Если это код мода — опиши `файл:строка` и исправь, если причина в `Source/Watchtower.cs`; иначе исключи появление этого предмета в фикстуре пробы.

Если найдёшь настоящую ошибку мода в `Source/Watchtower.cs` (а не в пробе), исправь её и опиши в отчёте отдельно. Ослаблять проверки до «засчитать без доказательства» запрещено: каждый PASS должен опираться на наблюдаемое состояние игры.

## Разрешённые пути записи

- `Tests/InGameWatchtowerProbe.cs`, `Tools/test_live_watchtower.ps1` (сохранять в UTF-8 с BOM, если есть кириллица)
- `Source/Watchtower.cs` — только для доказанной ошибки мода
- `Assemblies/TurboMegaMod.dll` (только через `.\Tools\build_assembly.ps1`)
- `Tools/Build/CodexWatchtowerProbeDeterminism/REPORT.md`, ACK, изолированные `TestRuns/`

## Запреты

Не редактируй `Delegation/QUEUE.json`, не делай `git commit`/`git push`, не трогай `StrategicOutpost*`, пользовательские сейвы и настройки, не используй inline `[Reflection.Assembly]::LoadFrom`. Перед запуском игры — `Get-Process RimWorld*` (если игра пользователя запущена — ACK `error`, чужой процесс не убивать). После тестов `Assemblies/TurboMegaMod.TestProbe.dll` должен отсутствовать.

## Критерий готовности

1. `.\Tools\build_assembly.ps1` и `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (missing 0).
2. `.\Tools\test_live_watchtower.ps1` — **три прогона подряд** fresh + reload зелёные на одном SHA-256 DLL, `runtimeErrors=0`.
3. Если менялся `Source/Watchtower.cs` — дополнительно `.\Tools\test_live_defense_turrets.ps1`.

`REPORT.md` до ~60 строк: вердикт, изменённые файлы, подтверждённая причина нестабильности, три профиля с числом проверок, SHA-256, отсутствие TestProbe.dll. При невозможности получить три зелёных прогона — ACK `error` с причиной.
