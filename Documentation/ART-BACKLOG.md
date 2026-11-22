# Art backlog: unique models

**Rule (user, 21.11.2026).** Everything new that the mod adds gets its own unique model or texture. That covers:
- items and weapons;
- apparel, faction clothing and hero gear;
- weapon and armor modules, ammo;
- buildings, turrets, vehicles;
- hero looks.

Borrowed vanilla textures are only placeholders. They are marked `<!-- TODO art -->` in the Defs. A content feature counts as finished only when its art is done.

## Status on 22.11.2026
Nearly every new thing now has its own art. A scan of Defs and Patches for texture paths that do not lead to our own `Textures/` folder finds only placeholders still in progress:
- **Done:**
  - legendaries, borax, weapon modules, backpacks;
  - faction apparel (32) and hero signature gear (26), installed for all body types;
  - 6 vehicles and 3 turrets;
  - icons of all 15 factions (Neon 56);
  - icons of 49 genes, abilities and xenotypes (Neon 58);
  - hunters field archive and lit hydroponics basin (Neon 59).
- **Also done on 22.11 (Claude):**
  - hero appearance and new traits (Neon 55);
  - ghoul, leviathan and female super mutant bodies (Neon 59; generic custom body gene);
  - synths of three generations, Nick Valentine, PAM and Eden with their own heads, bodies and xenotype icons, plus 17 synth gene icons (Neon 57/58; tests running).
- **Not planned yet:** female bodies for the other supernatural races, if the user wants them.

Re-check: `Select-String Defs -Recurse -Pattern 'TODO art'`. A texture path that is not under `Textures/` also marks borrowed vanilla art.
## How to produce it
- Earlier pilots: `XenotypeArtPilot` and `DemonArtSet` (see `Delegation/`). Reuse their pipeline and format: RimWorld textures, PNG with transparency, `_north/_east/_south` for apparel and buildings, `Graphic_StackCount` folders for stackable items.
- Each art batch is its own queue task. It ends with an in-game check: textures load with 0 `Could not load Texture2D` errors, and a portrait or screenshot is attached to the report.
- When a texture lands, replace the placeholder `texPath` and delete the `TODO art` comment.

To find what is still missing: `Select-String Defs -Recurse -Pattern 'TODO art'`.

## Схема (принята в 0.14)
- Neon рисует SVG: `viewBox 0 0 512 512`, контур `#121519` толщиной 10–14. Ответы лежат в `Delegation/StoryContent/Art/neon-raw-*.md`, SVG — в `Delegation/StoryContent/Art/Art/...`.
- `Tools/svg_to_png.ps1` нарезает PNG 256 px через Edge. `Tools/install_art.ps1` кладёт их в `Textures/Things/Item/Equipment/TMM/<defName>.png` (флаг `-TexDir` задаёт другую папку: постройки — `Things/Building/...`, снаряды — `Things/Projectile/...`), меняет `texPath` и снимает пометку «TODO art».
- `Tools/stage_neon_art.ps1` — альтернативный разборщик: стопки `_a/_b/_c` и папки `Things/TMM/...`. Для стопок `Graphic_StackCount` используется он.
- Готово в 0.14: 19 предметов (15 легендарок, распылитель буры, бак святой воды, 4 именных оружия).
- Дальше:
  - промпт `49b`, пункты 5–29;
  - одежда: 32 вещи фракций, 28 именных, 2 легендарные. Промпта ещё нет. Нужны значки и надетые виды north/south/east. Neon рисует Male, остальные телосложения получаем масштабированием.

## Одежда (с 21.11)
- Шаблоны посадки снимаются из игры: компонент `TextureExport` (`Tests/InGameTextureExportProbe.cs`) выгружает ванильные тела, рубаху, пыльник, силовую броню, голову и шляпы в `.rgba`. `Tools/rgba_to_png.ps1` переводит их в PNG и печатает рамки. PNG — ванильные текстуры, поэтому лежат только локально в `Tools/Build/ArtTemplates` и не коммитятся. Контуры для промптов: `Tools/trace_template.ps1`, готовые — в `Documentation/ArtTemplates/template_paths.txt`.
- Neon рисует вещь только на теле Male, три вида. `Tools/install_apparel_art.ps1 -Staged <папка>` пересчитывает её на Female, Thin, Hulk и Fat по рамкам ванильной вещи того же типа (Shell — пыльник, силовая броня — PowerArmor, остальное — рубаха), делает значок из вида south и прописывает `texPath` и `wornGraphicPath`. Головные уборы (Overhead/EyeCover) идут без телосложений.
- Промпты: `50` — одежда фракций (32), `51` — именные вещи и броня Защитника (26). По одной вещи (3 SVG) на ответ.

## Решения пользователя 21.11
- **Герои:** уникальная внешность через `HeroDef.appearance` (причёска, борода, голова, тело, цвета, татуировки; применяется и к старым сохранениям). Нет подходящей черты — добавляем новую и рисуем (промпт `55`).
- **Отдельные модели** обязательно: синты всех поколений, ПАМ, Ник Валентайн, Иден. Отдельная задача, промпт пока не выдан.
- **Значки фракций:** свой герб у каждой из 15 фракций (промпт `56`). Белый силуэт, игра окрашивает его цветом фракции.
