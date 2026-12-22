# CodexGearUxAudit

kind: accept · assignee: codex

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexGearUxAudit.json`.

## Цель

Провести независимый аудит 2-го этапа **v0.22** (фильтры доступности и сравнение 2 вещей в справочнике снаряжения + пресеты экипировки, индикатор склада и заказ недостающего на станках в окне униформы) поверх `53b23d5` и вынести однозначный вердикт (`ПРИНЯТЬ` или `ОТКЛОНИТЬ` с указанием `файл:строка`).

## Что проверить

1. **Новые и изменённые файлы Stage 2:**
   - `Source/GearCraftUtility.cs`: `CountInColonyStock`, `PawnAlreadyHas`, `IsResearchedForCraft`, `FindWorkbenchFor`, `TryQueueCraftBill`, `QueueMissingLoadoutBills`, пресеты `GearCraftUtility.Presets` (отсутствие null-рисков, защита от лимита 15 заданий на станке, корректная фильтрация запрещённых/незаспавненных предметов).
   - `Source/Dialog_GearCompare.cs`: построчное сравнение двух вещей (оружие/броня), расчёт урона/DPS/брони/штрафов, отсутствие утечек или делений на 0, кнопки открытия карточки и быстрого заказа на станке.
   - `Source/MainTabWindow_GearReference.cs`: фильтр доступности (`All` / `InColonyStock` / `CraftableNow` / `Researched`), слоты сравнения `[A]`/`[B]`, контекстное меню ПКМ без поломки ЛКМ по строке.
   - `Source/Dialog_UniformLoadout.cs`: сохранение `internal` конструктора для рефлексии в `InGameEquipmentProbe` + `Create(...)`, отображение остатков на складе в слотах, пресеты `ApplyPreset` (совместимость слоёв `CanWearTogether`), кнопка «Заказать недостающее».
   - `Languages/English/Keyed/GearUx.xml` и `Languages/Russian/Keyed/GearUx.xml`: паритет 30 ключей, корректные плейсхолдеры `{0}`, `{1}`, `{2}` без двоеточий.
   - `Tests/InGameGearUxProbe.cs`, `Tools/test_live_gear_ux.ps1`: отсутствие изменений схемы `Scribe` и производственных патчей `Harmony`.
2. **Сверка доказательств и статики на едином SHA `b20a1aa398eb0c06a2e7292bb1eaad5762fb5a114c714294b604748d822e903d`:**
   - Все 5 живых наборов на одном `SHA-256` (`b20a1aa398eb0c06a2e7292bb1eaad5762fb5a114c714294b604748d822e903d`):
     - `TestRuns/LiveGearUx-20261212-225856-267/Summary.json` (`11/11`)
     - `TestRuns/Equipment-FullSet-20261212-225953/Result.json` (`65/65`)
     - `TestRuns/ColonyRoles-FullSet-20261212-230319/Result.json` (`46/46`)
     - `TestRuns/LiveGarrisonUx-20261212-230458-023/Summary.json` (`28/28`)
     - `TestRuns/LiveSaveFixtures-20261212-230554/Summary.json` (`4/4`: `Old017`, `Old017Vehicles`, `Melior`, `Autosave-2`)
   - Проверь `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`), `git diff --check HEAD` (`0`), отсутствие `Assemblies/TurboMegaMod.TestProbe.dll` и процессов `RimWorld`.

## Разрешённые пути записи

- `Tools/Build/CodexGearUxAudit/REPORT.md`
- `Tools/Build/CodexWorkerState/CodexGearUxAudit.json`

## Жёсткие запреты

- Запрещено изменять `Source/`, `Defs/`, `Languages/`, `Patches/`, `Tests/`, `Assemblies/`, `Delegation/QUEUE.json`.
- Запрещено делать `git commit` и `git push`.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.

## Формат отчёта

В `Tools/Build/CodexGearUxAudit/REPORT.md` (до ~50 строк) укажи:
1. Вердикт первой строкой: **ПРИНЯТЬ** или **ОТКЛОНИТЬ**.
2. Текущий `SHA256` `Assemblies/TurboMegaMod.dll`, результат `check_assembly_refs.ps1` и `git diff --check HEAD`.
3. Сводку проверки кода Stage 2 и всех 5 прогонов с единым `SHA-256`.
4. При `ОТКЛОНИТЬ` — точный список находок `файл:строка`.
