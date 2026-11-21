**Режим: Canvas. Модель: Neon. Уровень рассуждений — средний.**

## Порядок ответа (важно)
Заполняй каждый ответ до ~1300 строк (не меньше ~1000, если файлы ещё остались): клади в один ответ столько файлов целиком, сколько влезает (все новые черты — XML + SVG — можно одним ответом), без вступлений, потом жди «дальше». Части называй `55_1`, `55_2`…

## Задача 55 — уникальная внешность 82 именных героев
Решение пользователя: у каждого героя своя узнаваемая внешность. Рисовать модели будем только там, где без этого нельзя (синты, ПАМ, Ник Валентайн, Иден — отдельная задача). Здесь — **настройка внешности ванильными средствами**: причёска, борода, форма головы, тело, цвет кожи и волос, татуировки.

В `HeroDef` уже есть блок:
```xml
<appearance>
  <hair>Messy</hair>            <!-- HairDef -->
  <beard>Stubble</beard>        <!-- BeardDef -->
  <headType>Male_AverageNormal</headType>
  <bodyType>Male</bodyType>
  <skinColor>(0.85,0.7,0.6,1)</skinColor>   <!-- RGBA 0..1; не указывай, если подходит случайный -->
  <hairColor>(0.25,0.18,0.1,1)</hairColor>
  <faceTattoo>Face_Line</faceTattoo>        <!-- только Ideology -->
  <bodyTattoo>Body_Wings</bodyTattoo>       <!-- только Ideology -->
</appearance>
```
Все поля необязательны. Подбирай по канону сериала и игр: Дин — короткие тёмно-русые волосы, щетина; Кастиэль — тёмные взъерошенные волосы, щетина; Мэксон — бритая голова, шрамы, борода; Хэнкок — гуль (у него ксенотип гуля, голову не трогай) и т. д. **Не трогай** `headType` у героев с ксенотипом (демон, ангел, гуль, супермутант, левиафан): у ксенотипа своя голова. `bodyType` ставь только по канону (крупный — `Hulk`, худой — `Thin`).

### Как подключать (патчами, без правки исходных файлов)
1. `Patches/HeroAppearance_Core.xml` — для **каждого** героя `PatchOperationAdd` в `Defs/TurboMegaMod.HeroDef[defName="..."]`, который добавляет `<appearance>` только с вещами **ядра** (Core).
2. `Patches/HeroAppearance_DLC.xml` — отдельные операции с `MayRequire="Ludeon.RimWorld.Royalty"` / `...Ideology` / `...Biotech` / `...Anomaly`: `PatchOperationAdd` в `.../appearance` нужного поля (причёска Royalty, голова Biotech, татуировки Ideology). Без DLC эти операции просто не применяются.

### Доступные значения (точные defName)
- Причёски ядра: Afro, Bald, Bob, Bowlcut, BraidedKnot, Bravo, BriefPonytail, Burgundy, Cleopatra, Curly, Cute, Decent, Elder, FancyBun, Firestarter, Flowy, Fringe, Frozen, GreasySwoop, Junkie, Keeper, Lackland, Locks, Long, Messy, Mohawk, Mop, Pigtails, Ponytails, Primal, Princess, Randy, Recruit, Revolt, Rockstar, Rookie, Savage, Scatman, ScorpionTail, Scrapper, Senorita, Shaved, ShaveTopBraid, Snazzy, Spikes, Sticky, Topdog, Troubadour, Tuft, Warden, Wavy
- Причёски Royalty: Anne, Artist, Elisabeth, Henry, Jane, Lisa, Mary, Richard, Stephen, Victoria, William
- Причёски Anomaly: DoubleTuft, LargeTuft, LongMess, LongOily, Parted, PatchyShave, RoughShave, ShavedMohawk, ShortCut, SideCut, SideSpikes
- Бороды ядра: Anchor, BeardCurly, Boxed, Braided, Bushy, BushyStyled, Circle, Classy, Curtain, Ducktail, Fork, French, Full, Goatee, Lincoln, LongDutch, Machete, Moustache, MuttonChops, NoBeard, Norse, OldDutch, Seer, SideWhiskers, SoulPatch, StacheAndChops, Stubble, TriBraid, Urist, VanDyke, Wizard
- Головы ядра: Female_AverageNormal, Female_AveragePointy, Female_AverageWide, Female_NarrowNormal, Female_NarrowPointy, Female_NarrowWide, Male_AverageNormal, Male_AveragePointy, Male_AverageWide, Male_NarrowNormal, Male_NarrowPointy, Male_NarrowWide
- Головы Biotech: Female_HeavyJawNormal, Male_HeavyJawNormal, Gaunt
- Головы Anomaly: DarkScholar_Female, DarkScholar_Male, Leathery_Female, Leathery_Male
- Тела: Male, Female, Thin, Hulk, Fat
- Татуировки Ideology: Body_Buttons, Body_Cross, Body_Heart, Body_Insect, Body_Jester, Body_Moon, Body_Power, Body_Rings, Body_Royal, Body_Scar, Body_Skeleton, Body_Skull, Body_Spike, Body_Sun, Body_Tiger, Body_Wings, Face_Cobweb, Face_Eclipse, Face_Headshot, Face_Line, Face_Love, Face_Oracle, Face_Pantheon, Face_Spider, Face_Stars, Face_Tear, Face_Tiger, Face_Warpaint, Face_Worried

### Герои
| defName | имя | фракция | пол | ксенотип | представление |
|---|---|---|---|---|---|
| TMM_Hero_arthur_maxson | Arthur Maxson | Brotherhood | Male | human |  |
| TMM_Hero_owen_lyons | Owen Lyons | Brotherhood | Male | human |  |
| TMM_Hero_sarah_lyons | Sarah Lyons | Brotherhood | Female | human |  |
| TMM_Hero_paladin_danse | Paladin Danse | Brotherhood | Male | human |  |
| TMM_Hero_captain_kells | Captain Kells | Brotherhood | Male | human |  |
| TMM_Hero_proctor_ingram | Proctor Ingram | Brotherhood | Female | human |  |
| TMM_Hero_colonel_autumn | Colonel Autumn | Enclave | Male | human |  |
| TMM_Hero_dr_curling | Dr. Charles Curling | Enclave | Male | human |  |
| TMM_Hero_sergeant_dornan | Sergeant Dornan | Enclave | Male | human |  |
| TMM_Hero_captain_richards | Captain Richards | Enclave | Male | human |  |
| TMM_Hero_fox | Fawkes | FriendlyMutants | Male | TMM_SuperMutant |  |
| TMM_Hero_uncle_leo | Uncle Leo | FriendlyMutants | Male | TMM_SuperMutant |  |
| TMM_Hero_strong | Strong | FriendlyMutants | Male | TMM_SuperMutant |  |
| TMM_Hero_erickson | Erickson | FriendlyMutants | Male | TMM_SuperMutant |  |
| TMM_Hero_virgil | Brian Virgil | FriendlyMutants | Male | TMM_SuperMutant |  |
| TMM_Hero_john_hancock | John Hancock | Ghouls | Male | TMM_Ghoul |  |
| TMM_Hero_kent_connolly | Kent Connolly | Ghouls | Male | TMM_Ghoul |  |
| TMM_Hero_charon | Charon | Ghouls | Male | TMM_Ghoul |  |
| TMM_Hero_edward_deegan | Edward Deegan | Ghouls | Male | TMM_Ghoul |  |
| TMM_Hero_daisy | Daisy | Ghouls | Female | TMM_Ghoul |  |
| TMM_Hero_gob | Gob | Ghouls | Male | TMM_Ghoul |  |
| TMM_Hero_captain_wes | Captain Wes | Gunners | Male | human |  |
| TMM_Hero_clint | Clint | Gunners | Male | human |  |
| TMM_Hero_tessa | Tessa | Gunners | Female | human |  |
| TMM_Hero_captain_bridget | Captain Bridget | Gunners | Female | human |  |
| TMM_Hero_baker | Baker | Gunners | Male | human |  |
| TMM_Hero_michael | Michael | Heaven | Male | TMM_Angel |  |
| TMM_Hero_lucifer | Lucifer | Heaven | Male | TMM_Angel |  |
| TMM_Hero_castiel | Castiel | Heaven | Male | TMM_Angel |  |
| TMM_Hero_gabriel | Gabriel | Heaven | Male | TMM_Angel |  |
| TMM_Hero_zachariah | Zachariah | Heaven | Male | TMM_Angel |  |
| TMM_Hero_naomi | Naomi | Heaven | Female | TMM_Angel |  |
| TMM_Hero_crowley | Crowley | Hell | Male | TMM_Demon |  |
| TMM_Hero_azazel | Azazel | Hell | Male | TMM_Demon |  |
| TMM_Hero_lilith | Lilith | Hell | Female | TMM_Demon |  |
| TMM_Hero_abaddon | Abaddon | Hell | Female | TMM_Demon |  |
| TMM_Hero_cain | Cain | Hell | Male | TMM_Demon |  |
| TMM_Hero_meg | Meg | Hell | Female | TMM_Demon |  |
| TMM_Hero_ruby | Ruby | Hell | Female | TMM_Demon |  |
| TMM_Hero_father_shaun | Father | Institute | Male | human |  |
| TMM_Hero_justin_ayo | Justin Ayo | Institute | Male | human |  |
| TMM_Hero_x6_88 | X6-88 | Institute | Male | human |  |
| TMM_Hero_madison_li | Dr. Madison Li | Institute | Female | human |  |
| TMM_Hero_kellogg | Conrad Kellogg | Institute | Male | human |  |
| TMM_Hero_alan_binet | Alan Binet | Institute | Male | human |  |
| TMM_Hero_dr_hess | Dr. Hess | MenOfLetters | Female | human |  |
| TMM_Hero_arthur_ketch | Arthur Ketch | MenOfLetters | Male | human |  |
| TMM_Hero_mick_davies | Mick Davies | MenOfLetters | Male | human |  |
| TMM_Hero_antonia_bevell | Lady Antonia Bevell | MenOfLetters | Female | human |  |
| TMM_Hero_kendricks | Mr. Kendricks | MenOfLetters | Male | human |  |
| TMM_Hero_preston_garvey | Preston Garvey | MinutemenHunters | Male | human |  |
| TMM_Hero_dean_winchester | Dean Winchester | MinutemenHunters | Male | human |  |
| TMM_Hero_sam_winchester | Sam Winchester | MinutemenHunters | Male | human |  |
| TMM_Hero_bobby_singer | Bobby Singer | MinutemenHunters | Male | human |  |
| TMM_Hero_ronnie_shaw | Ronnie Shaw | MinutemenHunters | Female | human |  |
| TMM_Hero_rufus_turner | Rufus Turner | MinutemenHunters | Male | human |  |
| TMM_Hero_ellen_harvelle | Ellen Harvelle | MinutemenHunters | Female | human |  |
| TMM_Hero_alpha_vampire | Alpha Vampire | MonsterClans | Male | Sanguophage |  |
| TMM_Hero_dick_roman | Dick Roman | MonsterClans | Male | TMM_Leviathan |  |
| TMM_Hero_eve | Eve | MonsterClans | Female | TMM_Leviathan |  |
| TMM_Hero_benny_lafitte | Benny Lafitte | MonsterClans | Male | Sanguophage |  |
| TMM_Hero_edgar | Edgar | MonsterClans | Male | TMM_Leviathan |  |
| TMM_Hero_henry_casdin | Henry Casdin | Outcasts | Male | human |  |
| TMM_Hero_specialist_olin | Specialist Olin | Outcasts | Female | human |  |
| TMM_Hero_scribe_silas | Scribe Silas | Outcasts | Male | human |  |
| TMM_Hero_defender_morrigan | Defender Morrigan | Outcasts | Female | human |  |
| TMM_Hero_paladin_vargas | Paladin Vargas | Outcasts | Male | human |  |
| TMM_Hero_scout_kessler | Scout Kessler | Outcasts | Male | human |  |
| TMM_Hero_desdemona | Desdemona | Railroad | Female | human |  |
| TMM_Hero_deacon | Deacon | Railroad | Male | human |  |
| TMM_Hero_tinker_tom | Tinker Tom | Railroad | Male | human |  |
| TMM_Hero_glory | Glory | Railroad | Female | human |  |
| TMM_Hero_alphonse_almodovar | Overseer Alphonse Almodovar | VaultTec | Male | human |  |
| TMM_Hero_gwen_mcnamara | Overseer Gwen McNamara | VaultTec | Female | human |  |
| TMM_Hero_stanislaus_braun | Dr. Stanislaus Braun | VaultTec | Male | human |  |
| TMM_Hero_vaulttec_rep | Vault-Tec Rep | VaultTec | Male | human |  |
| TMM_Hero_security_chief_kendall | Security Chief Kendall | VaultTec | Male | human |  |
| TMM_Hero_swan | Swan | WildMutants | Male | TMM_SuperMutant |  |
| TMM_Hero_fist | Fist | WildMutants | Male | TMM_SuperMutant |  |
| TMM_Hero_dead_eye | Dead Eye | WildMutants | Male | TMM_SuperMutant |  |
| TMM_Hero_mad_racer | Mad Racer | WildMutants | Male | TMM_SuperMutant |  |
| TMM_Hero_master_butcher | Master Butcher | WildMutants | Male | TMM_SuperMutant |  |


### Если подходящей черты нет — придумай новую (решение пользователя)
Если для героя нет нужной причёски, бороды или особой приметы (шрам, ожог, повязка), **заведи новую**:
- ``HairDef`` или ``BeardDef`` с ``defName`` ``TMM_Hair_<Имя>`` / ``TMM_Beard_<Имя>``, ``texPath`` ``Things/Pawn/Humanlike/Hairs/TMM/<defName>`` (бороды — ``.../Beards/TMM/<defName>``), ``styleTags`` как у ванильных;
- три SVG ``Art/Hair/<defName>_south.svg``, ``_north``, ``_east`` на 512-холсте по силуэту головы (контуры ниже). **Белые и светло-серые** тона: игра окрашивает их цветом волос. Контур ``#121519`` толщиной 8.
- Особые приметы (шрам, ожог) — ``TattooDef`` лица с ``MayRequire`` Ideology (без Ideology их просто не будет).
Новые черты (XML + 3 SVG каждая) — все вместе одним ответом, если влезают в ~1300 строк. Перечисли новые черты в конце.

Контуры головы (Male_Average_Normal, 512-холст):- `Male_Average_Normal_south`: `M212,160 L184,176 L172,192 L168,208 L164,224 L164,240 L164,256 L168,272 L172,288 L176,304 L184,320 L200,336 L228,352 L284,352 L312,336 L328,320 L336,304 L340,288 L344,272 L348,256 L348,240 L348,224 L344,208 L340,192 L328,176 L300,160 Z`
- `Male_Average_Normal_north`: `M212,160 L184,176 L172,192 L168,208 L164,224 L164,240 L164,256 L168,272 L172,288 L176,304 L184,320 L200,336 L228,352 L288,352 L316,336 L328,320 L336,304 L340,288 L344,272 L348,256 L348,240 L348,224 L344,208 L340,192 L328,176 L296,160 Z`
- `Male_Average_Normal_east`: `M216,160 L184,176 L172,192 L164,208 L160,224 L156,240 L156,256 L156,272 L164,288 L172,304 L188,320 L212,336 L260,352 L296,352 L336,336 L344,320 L348,304 L352,288 L352,272 L356,256 L356,240 L352,224 L348,208 L336,192 L320,176 L288,160 Z`

Файлы большие — разбей `HeroAppearance_Core.xml` на две части по фракциям (две части = два ответа, второй — продолжение того же файла, с тем же путём и пометкой «часть 2»), затем `HeroAppearance_DLC.xml`.