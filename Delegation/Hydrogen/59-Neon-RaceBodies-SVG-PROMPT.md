# Промпт 59 для Neon — тела гулей и левиафанов, женские тела рас, два предмета

## Порядок ответа (важно)
Заполняй каждый ответ до ~1300 строк (не меньше ~1000, если файлы ещё остались): клади в один ответ столько файлов целиком (XML, SVG), сколько влезает, без вступлений, потом жди «дальше». Части называй `59_1`, `59_2`… Над каждым блоком — путь файла. Порядок: сначала весь XML, потом SVG по разделам ниже.

## Задача 59
У рас мода уже есть свои головы (гуль, левиафан, супермутант, демон) и тело супермутанта, но **тела гулей и левиафанов ванильные**, а у супермутанта одно мужское тело на всех. По правилу проекта у нового всё своё. Сделай так же, как проверенный образец супермутанта ниже: свой `BodyTypeDef`, ген, который его назначает, и рисунки.

### 1. Гуль — `TMM_Ghoul`
- Тело: истощённое, ссохшееся, кожа слезает лоскутами, видны рёбра и сухожилия; рост и ширина как у ванильного Thin (контур ниже). Рисовать **светлыми серыми тонами** — игра окрашивает тело цветом кожи; тёмные детали (провалы, рёбра) — тёмно-серым, их окраска только затемнит.
- `Defs/BodyTypeDefs/BodyTypes_Ghoul.xml`: `TMM_Ghoul`, `bodyNakedGraphicPath` `Things/TMM/Xenotypes/Ghoul/Naked_TMM_Ghoul`, `bodyDessicatedGraphicPath` как у образца, смещения головы/одежды по Thin.
- Ген `TMM_Body_Ghoul` (`Defs/GeneDefs/Genes_GhoulBody.xml`), `bodyType` через тот же механизм, что `TMM_Body_SuperMutant` в образце; `iconPath` `UI/Icons/TMM/Genes/TMM_Body_Ghoul` (значок нарисуй тоже: стиль — цветной, плоские заливки, контур `#121519` 10–14, палитра гуля — выцветший зеленовато-серый и радиационный `#b6e04a`).
- Патч `Patches/Xenotype_GhoulBody.xml`: `PatchOperationAdd` гена в `Defs/XenotypeDef[defName="TMM_Ghoul"]/genes`.

### 2. Левиафан — `TMM_Leviathan`
- Тело: жилистое, вытянутое, с чёрными венами-щупальцами под кожей и вертикальной пастью-швом на животе (сомкнутой); рост как у ванильного Male, плечи уже. Светлые серые тона, вены — тёмные.
- Так же: `BodyTypes_Leviathan.xml` (`Things/TMM/Xenotypes/Leviathan/Naked_TMM_Leviathan`), ген `TMM_Body_Leviathan` (значок: фиолетово-бурый, слизисто-серый), патч в `TMM_Leviathan`.

### 3. Супермутант — женское тело `TMM_SuperMutantFemale`
- Тот же масштаб и мощь, что у мужского образца, но женский силуэт. `Things/TMM/Xenotypes/SuperMutant/Naked_TMM_SuperMutantFemale`.
- Назначение: отдельный ген `TMM_Body_SuperMutantFemale` с тем же значком, что у `TMM_Body_SuperMutant`. Выбор тела по полу Antigravity подключит кодом; в конце ответа перечисли, что для этого нужно.

### 4. Два предмета без своего рисунка
- `TMM_HuntersFieldArchive` — «полевой архив охотников»: прочный водонепроницаемый кейс-архив с ядром данных, записями о нечисти и защитными знаками. Предмет на полу, `Art/Items/TMM_HuntersFieldArchive.svg`, стиль предметов RimWorld (контур `#121519` 10–14, плоские заливки).
- `TMM_LitHydroponicsBasin` — «гидропонный бассейн с фитолампой»: постройка 1×4, `Graphic_Multi`, нужны `Art/Buildings/TMM_LitHydroponicsBasin_north.svg`, `_east`, `_south` (холст 128×512, `viewBox="0 0 128 512"` для north/south и `0 0 512 128` для east). Ванильный гидропонный бассейн, над ним — рама с фитолампой во всю длину.

### 5. Русский
`Languages/Russian/DefInjected/GeneDef/Genes_RaceBodies.xml` — label и description всех новых генов.

### Арт (имена файлов)
- тела: `Art/Bodies/Naked_TMM_Ghoul_south.svg`, `_north`, `_east`; так же `Naked_TMM_Leviathan_*`, `Naked_TMM_SuperMutantFemale_*` — на 512-холсте по контурам ниже;
- значки генов: `Art/GeneIcons/<defName>.svg`;
- предметы и постройка — как указано выше.
После последнего — строка «модели готовы».
## Контуры ванильного тела и головы (512-холст)
- `Naked_Male_south`: `M204,176 L168,192 L156,208 L152,224 L152,240 L152,256 L152,272 L156,288 L160,304 L164,320 L172,336 L176,352 L176,368 L180,384 L180,400 L192,416 L320,416 L328,400 L332,384 L332,368 L336,352 L340,336 L344,320 L352,304 L356,288 L356,272 L360,256 L360,240 L356,224 L352,208 L340,192 L308,176 Z`
- `Naked_Male_north`: `M204,176 L168,192 L156,208 L152,224 L152,240 L152,256 L152,272 L156,288 L160,304 L164,320 L172,336 L176,352 L176,368 L180,384 L180,400 L192,416 L320,416 L328,400 L332,384 L332,368 L336,352 L340,336 L344,320 L352,304 L356,288 L356,272 L360,256 L360,240 L356,224 L352,208 L340,192 L308,176 Z`
- `Naked_Male_east`: `M200,176 L180,192 L172,208 L168,224 L168,240 L172,256 L172,272 L176,288 L180,304 L180,320 L180,336 L180,352 L176,368 L176,384 L180,400 L196,416 L288,416 L300,400 L300,384 L304,368 L312,352 L316,336 L324,320 L332,304 L340,288 L344,272 L344,256 L344,240 L344,224 L336,208 L324,192 L296,176 Z`
- `Male_Average_Normal_south`: `M212,160 L184,176 L172,192 L168,208 L164,224 L164,240 L164,256 L168,272 L172,288 L176,304 L184,320 L200,336 L228,352 L284,352 L312,336 L328,320 L336,304 L340,288 L344,272 L348,256 L348,240 L348,224 L344,208 L340,192 L328,176 L300,160 Z`
- `Male_Average_Normal_north`: `M212,160 L184,176 L172,192 L168,208 L164,224 L164,240 L164,256 L168,272 L172,288 L176,304 L184,320 L200,336 L228,352 L288,352 L316,336 L328,320 L336,304 L340,288 L344,272 L348,256 L348,240 L348,224 L344,208 L340,192 L328,176 L296,160 Z`
- `Male_Average_Normal_east`: `M216,160 L184,176 L172,192 L164,208 L160,224 L156,240 L156,256 L156,272 L164,288 L172,304 L188,320 L212,336 L260,352 L296,352 L336,336 L344,320 L348,304 L352,288 L352,272 L356,256 L356,240 L352,224 L348,208 L336,192 L320,176 L288,160 Z`

## Проверенный образец: супермутант
### `Defs/BodyTypeDefs/BodyTypes_SuperMutant.xml`
```xml
<?xml version="1.0" encoding="utf-8"?>
<Defs>
  <!-- Super mutant body: copy of vanilla Hulk with its own naked texture (assigned by Gene_SuperMutantBody). -->
  <BodyTypeDef>
    <defName>TMM_SuperMutant</defName>
    <headOffset>(0.10, 0.34)</headOffset>
    <bodyNakedGraphicPath>Things/TMM/Xenotypes/SuperMutant/Naked_TMM_SuperMutant</bodyNakedGraphicPath>
    <bodyDessicatedGraphicPath>Things/Pawn/Humanlike/Bodies/Dessicated/Dessicated_Male</bodyDessicatedGraphicPath>
    <bodyGraphicScale>(1, 1.25)</bodyGraphicScale>
    <woundAnchors>
      <li>
        <rotation>South</rotation>
        <group>Torso</group>
        <offset>(0,0,-0.12)</offset>
        <range>0.33</range>
        <debugColor>(1,0,0,1)</debugColor>
      </li>
      <li>
        <rotation>South</rotation>
        <tag>LeftLeg</tag>
        <offset>(0.2,0,-0.45)</offset>
        <range>0.2</range>
        <debugColor>(0,1,0,1)</debugColor>
      </li>
      <li>
        <rotation>South</rotation>
        <tag>RightLeg</tag>
        <offset>(-0.2,0,-0.45)</offset>
        <range>0.2</range>
        <debugColor>(0,0,1,1)</debugColor>
      </li>
      <li>
        <rotation>South</rotation>
        <tag>LeftShoulder</tag>
        <offset>(0.35,0,0.025)</offset>
        <range>0.2</range>
        <debugColor>(1,1,0,1)</debugColor>
      </li>
      <li>
        <rotation>South</rotation>
        <tag>RightShoulder</tag>
        <offset>(-0.35,0,0.025)</offset>
        <range>0.2</range>
        <debugColor>(1,0,1,1)</debugColor>
      </li>
      <li>
        <rotation>South</rotation>
        <group>FullHead</group>
        <offset>(0, 0, 0)</offset>
        <range>0.2</range>
        <layer>Head</layer>
        <debugColor>(0,1,1,1)</debugColor>
      </li>
      <li>
        <rotation>South</rotation>
        <tag>RightEye</tag>
        <canMirror>false</canMirror>
        <offset>(-0.095, 0, 0.18)</offset>
        <range>0</range>
        <layer>Head</layer>
        <debugColor>(1,1,1,1)</debugColor>
      </li>
      <li>
        <rotation>South</rotation>
        <tag>LeftEye</tag>
        <canMirror>false</canMirror>
        <offset>(0.095, 0, 0.18)</offset>
        <range>0</range>
        <layer>Head</layer>
        <debugColor>(0,0,0,1)</debugColor>
      </li>
      <li>
        <rotation>West</rotation>
        <group>FullHead</group>
        <offset>(0, 0, 0)</offset>
        <range>0.21</range>
        <layer>Head</layer>
        <debugColor>(0,1,1,1)</debugColor>
      </li>
      <li>
        <rotation>West</rotation>
        <group>Torso</group>
        <offset>(0,0,-0.12)</offset>
        <range>0.35</range>
        <debugColor>(1,0,0,1)</debugColor>
      </li>
      <li>
        <rotation>West</rotation>
        <tag>LeftShoulder</tag>
        <offset>(-0.075,0,0.125)</offset>
        <range>0.2</range>
        <canMirror>false</canMirror>
        <debugColor>(1,1,0,1)</debugColor>
      </li>
      <li>
        <rotation>East</rotation>
        <tag>LeftLeg</tag>
        <offset>(-0.15,0,-0.475)</offset>
        <range>0.22</range>
        <canMirror>false</canMirror>
        <debugColor>(0,1,0,1)</debugColor>
      </li>
      <li>
        <rotation>East</rotation>
        <tag>RightShoulder</tag>
        <offset>(0.075,0,0.125)</offset>
        <range>0.2</range>
        <canMirror>false</canMirror>
        <debugColor>(1,0,1,1)</debugColor>
      </li>
      <li>
        <rotation>West</rotation>
        <tag>RightLeg</tag>
        <offset>(0.15,0,-0.475)</offset>
        <range>0.22</range>
        <canMirror>false</canMirror>
        <debugColor>(0,0,1,1)</debugColor>
      </li>
      <li>
        <rotation>East</rotation>
        <tag>RightEye</tag>
        <canMirror>false</canMirror>
        <offset>(0.175, 0, 0.18)</offset>
        <range>0</range>
        <layer>Head</layer>
        <debugColor>(1,1,1,1)</debugColor>
      </li>
      <li>
        <rotation>West</rotation>
        <tag>LeftEye</tag>
        <canMirror>false</canMirror>
        <offset>(-0.175, 0, 0.18)</offset>
        <range>0</range>
        <layer>Head</layer>
        <debugColor>(0,0,0,1)</debugColor>
      </li>
      <li>
        <rotation>East</rotation>
        <tag>RightEye</tag>
        <canMirror>false</canMirror>
        <narrowCrown>true</narrowCrown>
        <offset>(0.1, 0, 0.18)</offset>
        <range>0</range>
        <layer>Head</layer>
        <debugColor>(1,1,1,1)</debugColor>
      </li>
      <li>
        <rotation>West</rotation>
        <tag>LeftEye</tag>
        <canMirror>false</canMirror>
        <narrowCrown>true</narrowCrown>
        <offset>(-0.1, 0, 0.18)</offset>
        <range>0</range>
        <layer>Head</layer>
        <debugColor>(0,0,0,1)</debugColor>
      </li>
    </woundAnchors>
    <attachPoints>
      <li>
        <offset>(-.32, 0, .2)</offset>
        <type>PlatformRestraint0</type>
      </li>
      <li>
        <offset>(.32, 0, .2)</offset>
        <type>PlatformRestraint1</type>
      </li>
      <li>
        <offset>(.2, 0, -.5)</offset>
        <type>PlatformRestraint2</type>
      </li>
      <li>
        <offset>(-.2, 0, -.5)</offset>
        <type>PlatformRestraint3</type>
      </li>
    </attachPoints>
  </BodyTypeDef>
</Defs>
```

### `Defs/HeadTypeDefs/HeadTypes_SuperMutant.xml`
```xml
<?xml version="1.0" encoding="utf-8"?>
<Defs>
  <HeadTypeDef ParentName="AverageBase" MayRequire="Ludeon.RimWorld.Biotech">
    <defName>TMM_SuperMutantHead</defName>
    <graphicPath>Things/TMM/Xenotypes/SuperMutant/SuperMutantHead</graphicPath>
    <randomChosen>false</randomChosen>
    <gender>None</gender>
    <requiredGenes>
      <li>TMM_Head_SuperMutant</li>
    </requiredGenes>
    <eyeOffsetEastWest>(0.15, 0, 0.175)</eyeOffsetEastWest>
  </HeadTypeDef>
</Defs>
```

### `Defs/GeneDefs/Genes_SuperMutant.xml`
```xml
<?xml version="1.0" encoding="utf-8"?>
<!-- Super mutant look (user: "must be instantly recognisable"): own brutish head and a larger body. Biotech only. -->
<Defs>
  <GeneDef ParentName="GeneJawBase" MayRequire="Ludeon.RimWorld.Biotech">
    <defName>TMM_Head_SuperMutant</defName>
    <label>mutant skull</label>
    <description>Carriers of this gene have a massive skull with a heavy brow ridge, a noseless face, a brutal underbite and tusk-like lower teeth.</description>
    <iconPath>UI/Icons/Genes/Gene_HeavyBrow</iconPath>
    <canGenerateInGeneSet>false</canGenerateInGeneSet>
    <forcedHeadTypes>
      <li>TMM_SuperMutantHead</li>
    </forcedHeadTypes>
  </GeneDef>

  <GeneDef MayRequire="Ludeon.RimWorld.Biotech">
    <defName>TMM_Body_Giant</defName>
    <label>giant frame</label>
    <description>Carriers of this gene grow far larger than ordinary humans, towering over everyone around them.</description>
    <iconPath>UI/Icons/Genes/Gene_HeavyBrow</iconPath>
    <displayCategory>Cosmetic</displayCategory>
    <biostatCpx>1</biostatCpx>
    <canGenerateInGeneSet>false</canGenerateInGeneSet>
    <exclusionTags><li>TMM_DrawSize</li></exclusionTags>
    <modExtensions>
      <li Class="TurboMegaMod.GeneDrawScaleExtension">
        <scale>2.2</scale>
      </li>
    </modExtensions>
  </GeneDef>
  <GeneDef MayRequire="Ludeon.RimWorld.Biotech">
    <defName>TMM_Body_SuperMutant</defName>
    <label>mutant frame</label>
    <description>Carriers of this gene grow a hunched, massively muscled frame with huge shoulders and almost no neck.</description>
    <geneClass>TurboMegaMod.Gene_SuperMutantBody</geneClass>
    <iconPath>UI/Icons/Genes/Gene_BodyHulk</iconPath>
    <displayCategory>Cosmetic</displayCategory>
    <biostatCpx>1</biostatCpx>
    <canGenerateInGeneSet>false</canGenerateInGeneSet>
  </GeneDef>
</Defs>
```

### `Defs/XenotypeDefs/Xenotype_SuperMutant.xml`
```xml
<?xml version="1.0" encoding="utf-8"?>
<!-- Super mutant xenotype: huge green mutants created by the FEV virus. Biotech only. -->
<Defs>
  <XenotypeDef MayRequire="Ludeon.RimWorld.Biotech">
    <defName>TMM_SuperMutant</defName>
    <label>super mutant</label>
    <description>Huge green mutants created by the Forced Evolutionary Virus (FEV). Exceptionally strong, tough and immune to toxins, though simple-minded and slow to learn.</description>
    <descriptionShort>Huge green mutants created by the FEV virus. Exceptionally strong, robust and toxic-immune, but slow to learn.</descriptionShort>
    <iconPath>UI/Icons/Xenotypes/Neanderthal</iconPath>
    <inheritable>true</inheritable>
    <combatPowerFactor>1.4</combatPowerFactor>
    <genes>
      <!-- Appearance & Body -->
      <li>Skin_Green</li>
      <li>Body_Hulk</li>
      <li>Hair_BaldOnly</li>
      <li>Beard_NoBeardOnly</li>
      <li>TMM_Head_SuperMutant</li>
      <li>TMM_Body_Giant</li>
      <li>TMM_Body_SuperMutant</li>
      <!-- Physical Prowess & Durability -->
      <li>MeleeDamage_Strong</li>
      <li>Robust</li>
      <li>ToxResist_Total</li>
      <li>ToxicEnvironmentResistance_Total</li>
      <li>Pain_Reduced</li>
      <!-- Mental / Learning -->
      <li>Learning_Slow</li>
      <li>TMM_Metabolism_Mutant</li>
    </genes>
  </XenotypeDef>
</Defs>
```

