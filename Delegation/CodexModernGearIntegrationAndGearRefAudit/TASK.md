# CodexModernGearIntegrationAndGearRefAudit

kind: implement · assignee: codex · afterTask: CodexWallSpotlightFeature

Рабочий проект: `C:/Users/vanya/Downloads/Rimworld/RimWorld/Mods/Turbo-mega-mod-rimworld`.
Прочитай `Delegation/COORDINATION.md` и `Delegation/CODEX-WORKER.md`. Пиши ACK в `Tools/Build/CodexWorkerState/CodexModernGearIntegrationAndGearRefAudit.json`.

## Цель

Полноценно интегрировать современное военное снаряжение и обмундирование мира из пакетов Neon #80, #81 и #82:
- **#80:** `TMM_Gun_AK74M`, `TMM_Gun_M4A1_Carbine`, `TMM_Apparel_PlateCarrier`, `TMM_Apparel_TacticalFastHelmet` (`Defs/ThingDefs/Weapons_ModernMilitary.xml`, `Defs/ThingDefs/Apparel_ModernArmor.xml`);
- **#81:** `TMM_Gun_SVD_Dragunov`, `TMM_Gun_PKM_MachineGun`, `TMM_Gun_MP5_SubmachineGun`, `TMM_Gun_BenelliMFour`, `TMM_Apparel_RipstopDesertPants`, `TMM_Apparel_TacticalSoftshell` (`Defs/ThingDefs/Weapons_ModernArsenalTwo.xml`, `Defs/ThingDefs/Apparel_ModernTacticalTwo.xml`);
- **#82:** `TMM_Gun_MakarovPistol`, `TMM_Gun_GlockNineteen`, `TMM_Gun_ColtM1911_Pistol`, `TMM_Gun_DesertEagle`, `TMM_Apparel_OfficerPeakedCap`, `TMM_Apparel_SovietUshanka`, `TMM_Apparel_SpecialForcesBeret`, `TMM_Apparel_AltynAssaultHelmet`, `TMM_Apparel_BduWoodlandPants`, `TMM_Apparel_GorkaMountainPants` (`Defs/ThingDefs/Weapons_ModernSidearms.xml`, `Defs/ThingDefs/Apparel_WorldMilitaryGear.xml`)

в торговые/фракционные системы и провести аудит справочника снаряжения и слотов экипировки.

## Объём работ

1. **Торговцы и экипировка фракций:**
   - Изучи существующие `TraderKindDef` / `StockGenerator`, `Source/FactionApparel.cs`, `Source/LegendaryTraderGuard.cs`, `Defs/FactionDefs/` и `Defs/PawnKindDefs/`.
   - Обеспечь появление всех 20 предметов из пакетов #80, #81 и #82 в подходящих промышленных/военных торговых ассортиментах (например, оружейные/боевые караваны и орбитальные торговцы оружием) и в релевантных индустриальных/военных пулах пешек фракций (не ломая `LegendaryTraderGuard` и не выдавая современное оружие примитивным/средневековым фракциям).
2. **Аудит «Справочника снаряжения» (`Source/MainTabWindow_GearReference.cs`):**
   - Проверь, что все 20 новых предметов из #80, #81 и #82 (а также военная форма и текущие вещи мода) корректно отображаются в Справочнике снаряжения с верными характеристиками и русскими/английскими названиями.
   - Проведи аудит сортировки по КАЖДОМУ столбцу по возрастанию и убыванию при наличии предметов с отсутствующими/null/NaN значениями, и исправь найденные дефекты.
3. **Аудит слотов экипировки (`Source/EquipmentSlots.cs`, `Source/Dialog_UniformLoadout.cs`):**
   - Проверь совместимость слотов `OnSkin` (`RipstopDesertPants`, `BduWoodlandPants`, `GorkaMountainPants`), `Middle` (`PlateCarrier`), `Shell` (`TacticalSoftshell`) и `Overhead` (`TacticalFastHelmet`, `OfficerPeakedCap`, `SovietUshanka`, `SpecialForcesBeret`, `AltynAssaultHelmet`) с отдельным слотом силовой брони, ручным/автоматическим переодеванием, комплектами униформы и save/load (без тихого сброса или конфликта слотов).
4. **Пробы и локализация:**
   - Расширь `Tests/InGameFactionApparelProbe.cs` и/или `Tests/InGameEquipmentProbe.cs` проверками: попадание новых предметов #80, #81 и #82 в допустимые списки торговцев/фракций, наличие и сортировка всех колонок в `MainTabWindow_GearReference` без исключений, многослойное сосуществование с силовой бронёй и чистая перезагрузка.
   - Убедись в отсутствии ошибок локализации (`test_ingame_localization.ps1` / `localization` в `FactionApparel`).

## Разрешённые пути записи

- `Defs/ThingDefs/Weapons_ModernMilitary.xml`, `Defs/ThingDefs/Apparel_ModernArmor.xml`, `Defs/ThingDefs/Weapons_ModernArsenalTwo.xml`, `Defs/ThingDefs/Apparel_ModernTacticalTwo.xml`, `Defs/ThingDefs/Weapons_ModernSidearms.xml`, `Defs/ThingDefs/Apparel_WorldMilitaryGear.xml`
- Затрагиваемые `Defs/TraderKindDefs/*.xml`, `Defs/PawnKindDefs/*.xml`, `Defs/FactionDefs/*.xml`, `Patches/*.xml`
- `Source/FactionApparel.cs`, `Source/MainTabWindow_GearReference.cs`, `Source/EquipmentSlots.cs`
- `Languages/**`
- `Tests/InGameFactionApparelProbe.cs`, `Tests/InGameEquipmentProbe.cs`
- `Assemblies/TurboMegaMod.dll` (только через `.\Tools\build_assembly.ps1`)
- `Tools/Build/CodexModernGearIntegrationAndGearRefAudit/REPORT.md`, `Tools/Build/CodexWorkerState/CodexModernGearIntegrationAndGearRefAudit.json`, изолированные `TestRuns/`

## Жёсткие запреты и правила

- Не редактируй `Delegation/QUEUE.json`, не делай `git commit` и `git push`, не трогай `StrategicOutpost*`, пользовательские сейвы и настройки.
- Не используй inline `[Reflection.Assembly]::LoadFrom` в `powershell -Command`.
- Перед любым запуском RimWorld проверь `Get-Process RimWorld*` (если игра пользователя запущена — ACK `state: "error"`, чужой процесс не убивай). Закрывай только свой процесс, удаляй `Assemblies/TurboMegaMod.TestProbe.dll`.
- При провале проверки, которую нельзя честно исправить в разрешённых файлах, ставь ACK `state: "error"`.

## Обязательные команды проверки (на одном итоговом SHA-256)

1. `.\Tools\build_assembly.ps1`
2. `.\Tools\check_assembly_refs.ps1 -Dll Assemblies\TurboMegaMod.dll` (`missing 0`)
3. `.\Tools\test_ingame_localization.ps1` (`0 errors`)
4. `.\Tools\test_component.ps1 -Component FactionApparel -UseBuiltAssembly`
5. `.\Tools\test_component.ps1 -Component Equipment -UseBuiltAssembly`
6. `.\Tools\test_live_uniforms_and_emp.ps1`

В `Tools/Build/CodexModernGearIntegrationAndGearRefAudit/REPORT.md` (до ~60 строк) укажи: вердикт, изменённые файлы, команды и exit code, пути `TestRuns/`, ключевые поля (`passed`, `checks`, `runtimeErrors`, `unresolvedReferences`, `gpuLost`, единый `SHA256`) и отсутствие `Assemblies/TurboMegaMod.TestProbe.dll`.
