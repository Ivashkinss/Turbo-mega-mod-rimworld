# Patrol Shifts Design (Смены патрулирования)

Дата: 2026-11-29  
Статус: Проект архитектуры (следующий этап после регрессий 2026-11-29)

## 1. Контекст и ограничение ванильного расписания RimWorld

Инспекция IL `RimWorld.TimeAssignmentDef` и `RimWorld.TimeAssignmentSelector.DrawTimeAssignmentSelectorGrid` подтвердила:
- У `TimeAssignmentDef` только три значимых поля (`color`, `allowRest`, `allowJoy`).
- Метод `TimeAssignmentSelector.DrawTimeAssignmentSelectorGrid` жёстко перечисляет пять встроенных назначений (`Anything`, `Work`, `Joy`, `Sleep`, `Meditate`) и не подхватывает автоматически произвольные `TimeAssignmentDef` в стандартную сетку вкладки «Расписание».
- Уже сейчас `ColonyPatrol.CanPatrol(Pawn)` в [ColonyPatrol.cs](file:///c:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld/Source/ColonyPatrol.cs#L329-L356) читает текущее расписание пешки `pawn.timetable.CurrentAssignment` и запрещает выход на патруль в часы `TimeAssignmentDefOf.Sleep` и `TimeAssignmentDefOf.Joy`.

Вывод: вместо взлома жёстко зашитой ванильной сетки `TimeAssignmentSelector` или дублирования редактора 24 часов для каждой пешки смены должны жить в модели маршрутов/назначений патруля поверх нативного `pawn.timetable.CurrentAssignment` и часов суток `GenLocalDate.HourOfDay(Map)`.

## 2. Поэтапное внедрение (по `HYDROGEN-HANDOFF-2026-12-05.md`)

1. **Этап A (ближайший — испытание на одном маршруте):** временное окно смены и учёт родного расписания (`Anything` / `Work`) для одного маршрута, проверка подмены караула и паузы вне окна.
2. **Этап B (несколько маршрутов и пресеты):** пресеты (`Круглосуточно`, `День 06–18`, `Ночь 18–06`, `Вечер 16–00`, `Свой интервал`) и копирование окна в [ColonyPatrolUI.cs](file:///c:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld/Source/ColonyPatrolUI.cs).
3. **Этап C (отдельный этап — реакция на угрозы):** эскалация при врагах/огне/тревоге, возврат на маршрут и приоритеты боя. В этап A/B не смешивается.

## 3. Модель данных (минимальная и сейв-совместимая)

### 3.1. Режим часов на назначении / маршруте

Каждому назначению пешки (или сменному слоту на маршруте — лучше хранить на уровне пары `(pawn, routeId)` с простым дефолтом «без ограничений», чтобы старые сохранения из `0.18` не меняли поведение) добавляются два поля через `Scribe_Values` с безопасными значениями по умолчанию:
- `int shiftStartHour = 0` (`0..23`)
- `int shiftEndHour = 24` (`1..24`, где `shiftStartHour == 0 && shiftEndHour == 24` означает круглосуточно без фильтра часов; поддерживается переход через полночь, если `shiftStartHour > shiftEndHour`, например `20..06`: `hour >= 20 || hour < 6`)
- `bool allowDuringAnything = true` (если `false`, пешка патрулирует только в часы `TimeAssignmentDefOf.Work`, а в `Anything` занимается своими делами).

Почему хранение на уровне назначения лучше отдельного расписания на маршруте:
- Два поселенца на одном маршруте легко образуют посменную вахту: Пешка 1 — `День (06–18)`, Пешка 2 — `Ночь (18–06)`.
- Обратная совместимость: при загрузке старого сохранения без XML-тегов `shiftStartHour=0`, `shiftEndHour=24`, `allowDuringAnything=true` поведение всех существующих маршрутов остаётся прежним (`0` миграционных ошибок).

### 3.2. Логика допуска `IsWithinShift(Pawn, Assignment, Map)`

1. Проверка базы `CanPatrol(pawn)` сохраняется: колонист подходит, не в призыве/нокдауне/срыве, приоритет работы `TMM_Patrol > 0`.
2. Нативное расписание пешки всегда имеет приоритет для сна и отдыха:
   - `Sleep` / `Joy` (и `Meditate`, если нужно не сбивать пси-медитацию — опционально, или пока оставить как `Sleep`/`Joy`) -> патруль запрещён.
   - Если `allowDuringAnything == false` и `assignment == TimeAssignmentDefOf.Anything` -> патруль запрещён.
3. Текущий час карты `int hour = GenLocalDate.HourOfDay(map)` (`0..23`):
   - `0..24` -> всегда `true`.
   - `start < end` -> `hour >= start && hour < end`.
   - `start > end` (ночная смена через 00:00) -> `hour >= start || hour < end`.

### 3.3. Мягкое завершение смены в `JobDriver_ColonyPatrol`

Чтобы патрульный не бросал пост за 1 тик до конца маршрута и не телепортировался:
- В `MakeNewToils()` на `Toil` ожидания в точке и перехода к следующей точке добавляется `AddEndCondition(() => PatrolUtility.IsPawnAllowedNow(pawn) ? JobCondition.Ongoing : JobCondition.Succeeded)` (проверяется раз в ~120 тиков или при завершении точки, без лишней нагрузки на каждый тик).
- Как только смена закончилась (или наступило время сна `TimeAssignmentDefOf.Sleep` по расписанию игрока), активный `JobDriver_ColonyPatrol` корректно завершается (`JobCondition.Succeeded`), освобождая пешку для сна/других работ, а сменщик на этот же маршрут в это время подхватывает работу через `WorkGiver_ColonyPatrol`.

## 4. Интерфейс в `Dialog_ColonyPatrolManager`

Ширина окна `Dialog_ColonyPatrolManager` уже увеличена до `920x560` в [ColonyPatrolUI.cs](file:///c:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld/Source/ColonyPatrolUI.cs):
- В правой колонке (`Подходящие поселенцы`) для назначенной на выбранный маршрут пешки рядом с кнопкой назначения показывается компактная кнопка-бейдж смены, например `24ч` / `06–18` / `18–06` / `Работа` (с `TooltipHandler.TipRegion`).
- Клик по бейджу открывает `FloatMenu` с быстрыми пресетами (без перегрузки таблицы):
  - `Всегда (кроме Сна/Отдыха)` (`0–24`)
  - `Дневная смена (06:00–18:00)`
  - `Ночная смена (18:00–06:00)`
  - `Утренняя (06:00–14:00)` / `Вечерняя (14:00–22:00)`
  - Переключатель `Только в часы «Работа»` (по `pawn.timetable.CurrentAssignment == Work`).
- Для пешек, у которых на часах текущей смены стоит `Sleep`, можно подсвечивать подсказку при наведении, чтобы игрок видел конфликт расписания.

## 5. План проверки в игре (до приёмки)

Проба `InGamePatrolShiftsProbe.cs` на одном маршруте из 2 точек:
1. Свежая игра: две пешки назначены на один маршрут — `Day` (`06–18`) и `Night` (`18–06`), приоритет `TMM_Patrol = 1`.
2. При времени суток `10:00`: патруль берёт только `Day` (`Night` свободна/делает прочие задачи).
3. При смене времени/прогоне до `20:00`: `Day` корректно завершает джоб, `Night` заступает на тот же маршрут.
4. При выставлении `Sleep` в `pawn.timetable` во время активного окна смены — пешка прекращает патруль и идёт спать.
5. `Save` + `Reload`: сохраняются `shiftStartHour`, `shiftEndHour`, `allowDuringAnything`, активная смена продолжает работать без ошибок и битых ссылок.
