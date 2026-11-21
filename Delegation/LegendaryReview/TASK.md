# LegendaryReview — приёмка легендарного оружия и буры (только чтение)

kind: accept · assignee: codex

Встроено в 0.13 (код Neon, интеграция Antigravity, Codex не смотрел): `Source/LegendaryItems.cs` (`LegendaryRegistry` — единственный экземпляр каждой легендарки в мире, эффекты попаданий), `Defs/ThingDefs/Legendary_Weapons.xml`, `Legendary_Apparel.xml`, `Borax.xml` (распылитель, турель, ресурс), `Defs/DamageDefs/Damages_Legendary.xml`, `Defs/HediffDefs/Hediffs_Legendary.xml`. Проба `Tests/InGameLegendaryProbe.cs` — 25/25.

## Проверить (только P1)
1. Единственность: может ли легендарка задвоиться (крафт, награда квеста, торговец, возрождение после уничтожения/потери, загрузка сейва) или исчезнуть навсегда из-за реестра.
2. Кольт: 13 зарядов, перезарядка серебряными пулями (`EquipmentSlots` `CompColtAmmo`) — нет ли бесконечных зарядов или двойного списания.
3. Бура против Дика Романа/левиафанов: неуязвимость Дика снимается только бурой, нет обхода и нет софтлока сюжета.
4. Эффекты попаданий (казнь, ожоги): рекурсия урона, срабатывание на неправильных целях, работа без Biotech/Anomaly.

**Только чтение. Игру и сборку не запускать.** Cecil — `Tools/cecil_methods.ps1`. Бюджет ~2%. Вердикт и находки с файл:строка, сценарием и минимальной правкой.
Отчёт: `Tools/Build/CodexLegendaryReview/REPORT.md`. Ack: `Tools/Build/CodexWorkerState/LegendaryReview.json`.