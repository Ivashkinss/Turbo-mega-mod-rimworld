# Пользовательский бэклог багов и улучшений (13.12.2026)

Все 6 задач поставлены в `Delegation/QUEUE.json` со статусом `pending` и `assignee: codex` в последовательную цепочку через `afterTask` (порядок #1 → #6), чтобы Codex выполнял их строго по одной без конфликтов сборки и игровых тестов.

## Цепочка исполнения Codex

1. **`Codex_PromotionCeremonyArrivalFix` — Баг церемонии повышения (`accepted`)**
   - Задача: `Delegation/Codex_PromotionCeremonyArrivalFix/TASK.md`
   - Отчёт: `Tools/Build/Codex_PromotionCeremonyArrivalFix/REPORT.md`
   - При повышении повышаемый колонист физически идёт к точке церемонии (с запасным поиском клетки в радиусе 3).

2. **`Codex_BuildingClimatePanel` — Климатическая панель для зданий (`accepted`)**
   - Задача: `Delegation/Codex_BuildingClimatePanel/TASK.md`
   - Отчёт: `Tools/Build/Codex_BuildingClimatePanel/REPORT.md`
   - Отдельная комнатная климатическая панель (нагрев + охлаждение по площади и перепаду, без освещения).

3. **`Codex_ConvertLetterQuestsToQuestsTab` — Перенос наших квестов из писем в раздел «Задания» (`accepted`)**
   - Задача: `Delegation/Codex_ConvertLetterQuestsToQuestsTab/TASK.md`
   - Отчёт: `Tools/Build/Codex_ConvertLetterQuestsToQuestsTab/REPORT.md`
   - Все 158 `StoryQuestDef` и фракционные письма-события отображаются и отслеживаются в штатной вкладке «Задания» (`Quests`).

4. **`Codex_NuclearReactorAndUpgradeQuests` — Ядерный реактор и цепочка квестов улучшения (`accepted`)**
   - Задача: `Delegation/Codex_NuclearReactorAndUpgradeQuests/TASK.md`
   - Отчёт: `Tools/Build/Codex_NuclearReactorAndUpgradeQuests/REPORT.md`
   - Уникальная постройка (1 на колонию): от `10 800 W` при постройке до `36 000 W` по итогам 3 заданий улучшения в разделе «Задания».

5. **`Codex_WowStyleEquipmentUiAndCraftableGear` — Редактор и окно снаряжения в стиле WoW + крафт новинок (`accepted`)**
   - Задача: `Delegation/Codex_WowStyleEquipmentUiAndCraftableGear/TASK.md`
   - Отчёт: `Tools/Build/Codex_WowStyleEquipmentUiAndCraftableGear/REPORT.md`
   - Окно снаряжения и редактор формы в стиле WoW с переключателем слоёв, `+`/`-` сравнением статов при замене вещи и рецептами крафта всех 77 серийных предметов.

6. **`Codex_RoomCategorizedFurniturePack` — Мебель с подкатегориями по комнатам (`accepted`)**
   - Задача: `Delegation/Codex_RoomCategorizedFurniturePack/TASK.md`
   - Отчёт: `Tools/Build/Codex_RoomCategorizedFurniturePack/REPORT.md`
   - 14 новых предметов мебели (41 текстура PNG 256×256) во вкладках Архитектора «Казарма», «Гостиная» и «Спальня».
