# LegendaryDedupeFix — легендарка уничтожает сама себя (P1, найдено Claude 22.11)

kind: implement + run · assignee: gemini (Antigravity) · **ПРИОРИТЕТ: сразу после текущей задачи, до SignatureGearMigration**

## Ошибка
`Source/LegendaryItems.cs` (после LegendaryFix):
- `HasActiveInstance(def, exclude)` (~стр. 270–288): если живой экземпляр, кроме `exclude`, не найден, возвращает `true` только потому, что в `grantedThingIds` есть запись для def — **даже если эта запись указывает на сам `exclude`**.
- `CompLegendaryItem.PostSpawnSetup(false)` и `PostPostMake` при `true` вызывают `parent.Destroy(Vanish)`.

Сценарии потери единственной легендарки:
1. Колонист бросает легендарку из инвентаря или снимает с себя оружие на землю, караван выгружается → `PostSpawnSetup(false)`; поиск, исключая сам предмет, ничего не находит; запись указывает на этот же предмет → **предмет уничтожен**.
2. `TryGrant` с настоящей капсулой: предмет в капсуле, `grantedThingIds[def] = item.ThingID`, капсула открывается → спавн → то же самое.
Проба этого не ловит: `TestDropOverride` спавнит предмет напрямую до записи в реестр.

## Исправление (минимальное)
1. В `HasActiveInstance`: резерв без живого экземпляра считается занятым, только если записанный ID **не равен** `exclude.ThingID`:
   `string tracked; if (grantedThingIds.TryGetValue(def.defName, out tracked) && (exclude == null || tracked != exclude.ThingID)) return true;`
2. В `CompLegendaryItem.PostPostMake`/`PostSpawnSetup`: **уничтожать только если найден другой живой экземпляр** (`FindLiveLegendary(def, parent) != null`), а не по одному резерву. Если найден только устаревший резерв — переписать резерв на `parent` (`RegisterExisting` с заменой) и не уничтожать.
## Проба (`Legendary`)
- Выдача через **настоящую** капсулу (без `TestDropOverride`) — после приземления предмет жив и на карте.
- Пешка с легендаркой в инвентаре бросает её (`TryDrop`) — предмет жив на земле; снимает оружие (`TryDropEquipment`) — жив.
- Настоящий дубликат (`ThingMaker.MakeThing` при живом оригинале) — всё ещё уничтожается.
## Проверка
`Legendary` fresh + reload (3 раза, как в LegendaryFix), `Equipment`; 0 ERROR.
- Папку ответа Neon создаёт пользователь. Ответы — файлы `.md` (`NN_1.md`, `NN_2.md`…). **Если папки нет или она пуста, запиши `blocked: waiting for Neon` и бери следующую задачу.** Когда файлы появятся, задача снова доступна.
- Разбор: код — `./Tools/stage_neon_code.ps1 -Folder <папка>` (берёт новейший файл из `Delegation/Hydrogen/Inbox`, поэтому сначала склей части по порядку в один файл в Inbox); SVG — регулярным выражением по путям `Art/...svg` (образец — `Tools/stage_neon_art.ps1`).
- Собрать: `./Tools/build_assembly.ps1`; строки `// CHECK API` и `// CHECK VF` сверять через `Tools/cecil_methods.ps1`, `Tools/cecil_fields.ps1`, `Tools/check_assembly_refs.ps1` (только из файлов, не inline).
- Прогоны: `./Tools/test_component.ps1 -Component <X> -FullSet -UseBuiltAssembly -TimeoutSeconds 900`, проверка после загрузки — `Tools/test_<x>_reload.ps1 -Profile <TestRoot>`. Все прогоны на одной итоговой DLL. 0 ERROR, 0 `Could not load Texture2D`. Окна игры держит за краем экрана `Tools/hide_test_windows.ps1` — запусти его в фоне, если он не работает.
- Логику Neon не менять без причины; каждое изменение — в отчёт. Не коммитить: коммитит Claude.
Сдача: `Tools/Build/GeminiLegendaryDedupeFix/REPORT.md` (что сделано, что изменено в коде Neon, все прогоны с SHA256 DLL, раздел «Куда смотреть Claude»).
