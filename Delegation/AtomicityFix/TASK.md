# AtomicityFix — оставшиеся P1 Codex из FixesRecheck

kind: implement + run · assignee: gemini (Antigravity)

Отчёт Codex: `Tools/Build/CodexFixesRecheck/REPORT.md` (вердикт НЕ ПРИНИМАТЬ по всем четырём). **Claude уже сделал (22.11):** SaveHygiene — удаление только null/Discarded (дифф Codex); LegendaryRegistry — резерв не снимается при сверке после загрузки, если вещь не найдена. Эти два пункта не трогай.

## Сделать (каждый пункт — минимальная правка + проверка в пробе, где возможно)
1. **Кольт: заряд без списания** (`Source/EquipmentSlots.cs:1262–1285, 1314–1324`). Начислять заряды только после подтверждённого уничтожения/списания патронов; при возврате патронов в catch — восстанавливать исходный счётчик зарядов.
2. **Серебро миссии в ExposeData** (`Source/OutpostCaravanLogistics.cs:1102–1124, 1204–1217, 2537–2596`). Не переносить вещи во время сериализации: возврат/аудит — на игровом потоке до `Scribe` (тик) либо отложить до следующего тика. Сценарий Codex: формирование потеряло Lord, носитель в WorldPawns с серебром, сохранение → две записи одного груза.
3. **Серебро без держателя при исключении** (`OutpostCaravanLogistics.cs:2560–2596, 2624–2655, 2660–2704`; `Source/StoryPaymentLimbo.cs:86–96`). В каждом пути после Remove/DeSpawn — `finally`, гарантирующий владельца (носитель → карта → Limbo) и проверку результата `Hold`/`TryAdd`; Limbo не должен отбирать вещь у другого держателя.
4. **Вложенный SplitOff** (`Source/StoryPayment.cs:845–889, 1089–1102`). Вместо статической `s_lastSplitPiece` — захват, привязанный к конкретной исходной стопке и глубине вызова.
5. **Повтор отката пешки** (`Source/StoryPawnTransfer.cs:374–392, 445–462, 519–539`). `RetryPendingRollbacks` вызывать из игрового тика (WorldComponent), список сделать сохраняемым в этом компоненте.
6. **[СДЕЛАНО Claude 22.11 13:40 — не трогай `Source/SignatureGear.cs`]** **Именные вещи** (`Source/SignatureGear.cs:405–479`). Не уничтожать одежду и оружие существующей пешки: замена стартового снаряжения только в момент генерации героя; позже — только в свободные совместимые слоты.
7. **Слоты снаряжения не атомарны** (`EquipmentSlots.cs:614–674, 768–835`). Фиксировать переход владения и восстанавливаться по фактическому состоянию при исключении (установка и снятие).
8. **Списание модуля за попадание** (`EquipmentSlots.cs:2096–2172`). Вести область «источник урона = экземпляр оружия» для поддерживаемых источников, восстанавливать прежнюю область в Harmony finalizer, убрать подбор по Def.
## Проверка
`Legendary`, `Equipment`, `SignatureGear`, `OutpostCaravan` (+reload), `StoryStages` (+reload), `StoryHotel` (+reload), `HeroRegistry` (+reload) на одной DLL; 0 ERROR. Потом Claude отдаст Codex на перепроверку.
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiAtomicityFix/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
