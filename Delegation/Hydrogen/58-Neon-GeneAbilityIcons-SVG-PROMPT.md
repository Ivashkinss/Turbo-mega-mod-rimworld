# Промпт 58 для Neon — свои значки генов, способностей и ксенотипов (SVG)

## Порядок ответа (важно)
Заполняй каждый ответ до ~1300 строк (не меньше ~1000, если значки ещё остались): примерно 20–25 значков за ответ, по порядку таблицы, без вступлений, потом жди «дальше». Части называй `58_1`, `58_2`… Над каждым блоком — путь файла.

## Задача 58
У 66 генов, способностей и ксенотипов мода сейчас чужие ванильные иконки: у ангела, демона, гуля, левиафана и супермутанта — значки базового человека, импида, пустынника, сангвофага и неандертальца. У пяти разных генов один и тот же значок пищеварения. По правилу проекта у всего нового свой рисунок. Нарисуй свой значок каждому из 66.

### Стиль
- `viewBox="0 0 512 512"`, прозрачный фон. Игра показывает значок на ~64 px, а в списке генов на 32 px, поэтому крупная простая форма на ~80% холста по центру, без мелочи тоньше 16 единиц и без текста.
- Без градиентов, фильтров и `<image>`; только `path`, `circle`, `ellipse`, `rect`, `polygon`, `g`.
- **Гены (`GeneDef`) и способности (`AbilityDef`)** — цветные, как ванильные: плоские заливки 2–4 тонов с тёмным контуром `#121519` толщиной 10–14. Палитра по расе:
  - ангел — белый, золото `#e8c25a`, небесно-голубой;
  - демон — чёрный, тёмно-красный `#8e1b1b`, серно-жёлтый;
  - супермутант — болотно-зелёный `#6f8a3a`, ржавый;
  - гуль — выцветший зеленовато-серый, радиационный жёлто-зелёный `#b6e04a`;
  - левиафан — фиолетово-бурый, слизисто-серый;
  - синт — сталь `#9aa5b1`, белый пластик, голубой индикатор `#4fc3f7`.
- **Ксенотипы (`XenotypeDef`)** — как ванильные значки ксенотипов: сплошной белый силуэт головы или знака расы (`#ffffff`) без контура, детали — прозрачными вырезами (`fill-rule="evenodd"`).
- Значок должен говорить о сути гена: читай описание в таблице. Гены одной расы — в общем стиле, но различимы между собой.

### Имена файлов
- ген: `Art/GeneIcons/<defName>.svg`
- способность: `Art/AbilityIcons/<defName>.svg`
- ксенотип: `Art/XenotypeIcons/<defName>.svg`

### Список (66)
| defName | тип | название | суть (из описания) |
|---|---|---|---|
| `TMM_Ability_HealingTouch` | AbilityDef | healing touch | Press two fingers to a living target's forehead to channel divine grace, instantly closing 3-4 fresh wounds and purging 50% of active infect... |
| `TMM_Ability_TrueVisage` | AbilityDef | true visage | Briefly unleash overwhelming celestial light through the vessel's eyes, searing the retinas (-70% sight for 6 hours) and stunning all non-an... |
| `TMM_Ability_BlackSmokeShift` | AbilityDef | black smoke shift | Dissolve into billowing sulfur smoke to rapidly relocate up to 12 cells away, stunning hostile foes within 2 cells of the destination for 2 ... |
| `TMM_Ability_InfernalWhisper` | AbilityDef | infernal whisper | Project dark psychic static into a victim's mind from up to 10 cells away, reducing consciousness by 25% and slowing work and aiming by 30% ... |
| `TMM_Ability_MutantWarRoar` | AbilityDef | mutant war roar | Unleash an earth-shaking bellow that floods the mutant with adrenaline (+25% manipulation and speed for 20 seconds) while slowing nearby mor... |
| `TMM_Ability_GlowingPulse` | AbilityDef | glowing one's pulse | Release a blinding green wave of radiation within 4.5 cells, rapidly healing nearby ghouls and super mutants while inflicting +25% toxic bui... |
| `TMM_Ability_DevourMaw` | AbilityDef | abyssal devouring maw | Unhinge the jaw into a razor-lined maw to tear flesh from an adjacent living creature, dealing 45 armor-piercing bite damage, restoring 40% ... |
| `TMM_Ability_PredatoryMimicry` | AbilityDef | predatory DNA mimicry | Sample a nearby living humanoid or corpse to copy its skin color and hair for 48 hours, granting +25% to social impact, negotiation, and tra... |
| `TMM_Wings_Angel` | GeneDef | angel wings | Carriers of this gene grow a pair of large white feathered wings from the shoulder blades. |
| `TMM_Eyes_Angel` | GeneDef | radiant eyes | Carriers of this gene have eyes that glow with a cold blue-white light. |
| `TMM_Headbone_DemonHorns` | GeneDef | demon horns | Carriers of this gene grow long, ridged horns that curve up and outward from the skull. |
| `TMM_Headbone_DemonHornsSmall` | GeneDef | demon spikes | Carriers of this gene grow two short, straight horns above the forehead. |
| `TMM_Headbone_DemonHornsRam` | GeneDef | ram horns | Carriers of this gene grow heavy horns that curl around the sides of the head. |
| `TMM_Tail_Demon` | GeneDef | demon tail | Carriers of this gene grow a long, thin tail ending in an arrow-shaped tip. |
| `TMM_Eyes_Devil` | GeneDef | devil eyes | Carriers of this gene have burning amber eyes with slit pupils. |
| `TMM_Eyes_DemonBlack` | GeneDef | black demon eyes | Carriers of this gene have eyes that are entirely black, without whites or irises. |
| `TMM_Head_Ghoul` | GeneDef | ghoul skull | Carriers of this gene have a gaunt, radiation-ravaged head: no nose, no lips over the teeth, sunken eyes and patches of peeling skin. |
| `TMM_Head_Leviathan` | GeneDef | leviathan maw | Carriers of this gene have black veins under the skin and a mouth that splits from ear to ear into rows of needle teeth. |
| `TMM_Metabolism_Angelic` | GeneDef | angelic metabolism | Carriers of this gene draw sustenance from a divine source. It fully pays for the metabolic cost of the other angelic genes. |
| `TMM_Metabolism_Demonic` | GeneDef | demonic metabolism | Carriers of this gene sustain their mortal vessels with infernal energy. It fully pays for the metabolic cost of the other demonic genes. |
| `TMM_Metabolism_Mutant` | GeneDef | FEV mutant metabolism | Hyper-efficient FEV biochemistry balances the baseline metabolic cost of the super mutant xenotype, leaving only the extra caloric demand of... |
| `TMM_Metabolism_Ghoul` | GeneDef | ghoul metabolism | Irradiated necrotic tissue operates on minimal baseline nutrition, fully offsetting the metabolic cost of other ghoul genes. |
| `TMM_Metabolism_Leviathan` | GeneDef | leviathan metabolism | Primordial Purgatory physiology offsets the baseline metabolic cost of Leviathan genetic traits. |
| `TMM_Head_SuperMutant` | GeneDef | mutant skull | Carriers of this gene have a massive skull with a heavy brow ridge, a noseless face, a brutal underbite and tusk-like lower teeth. |
| `TMM_Body_Giant` | GeneDef | giant frame | Carriers of this gene grow far larger than ordinary humans, towering over everyone around them. |
| `TMM_Body_SuperMutant` | GeneDef | mutant frame | Carriers of this gene grow a hunched, massively muscled frame with huge shoulders and almost no neck. |
| `TMM_Gene_AngelCelestialGrace` | GeneDef | celestial grace | Carriers of divine grace move with unnatural speed, shrug off bleeding, and resist mortal aging. This radiant energy binds the angel to its ... |
| `TMM_Gene_AngelHealingTouch` | GeneDef | healing touch | By pressing two fingers to a mortal's forehead, the angel channels pure grace to mend torn flesh and purge infections. The effort drains the... |
| `TMM_Gene_AngelTrueVisage` | GeneDef | true visage | The angel briefly lets its overwhelming celestial light flare through its vessel's eyes. Mortals caught in the radiance suffer searing retin... |
| `TMM_Gene_AngelEnochianVulnerability` | GeneDef | enochian vulnerability | Ancient Enochian sigils and celestial bronze disrupt the angel's grace, stripping away its supernatural resilience. Under enchanted blades, ... |
| `TMM_Gene_DemonBlackSmoke` | GeneDef | black smoke shift | The demon momentarily dissolves into a billowing cloud of sulfur-scented black smoke to cross obstacles. Reforming abruptly disorients nearb... |
| `TMM_Gene_DemonMindCloud` | GeneDef | infernal whisper | Projecting dark psychic static into a victim's mind, the demon clouds their thoughts with dread and confusion. Weak-willed targets struggle ... |
| `TMM_Gene_DemonCrossroadsGuile` | GeneDef | crossroads guile | Centuries of bargaining for mortal souls have honed the demon's silver tongue and predatory charm. They effortlessly sway traders and intimi... |
| `TMM_Gene_DemonHolyBane` | GeneDef | bane of salt and holy water | Consecrated water sears demonic flesh like boiling acid, while rock salt blasts tear through their vessel's endurance, dealing +200% damage. |
| `TMM_Gene_MutantFevMusculature` | GeneDef | FEV titan frame | Forced Evolutionary Virus hyper-densifies muscle fibers and bone structure. Super mutants effortlessly haul massive loads and handle heavy m... |
| `TMM_Gene_MutantRadRegeneration` | GeneDef | irradiated metabolism | Mutated cellular repair mechanisms thrive on ambient radiation. Instead of suffering sickness during toxic fallout or on polluted terrain, t... |
| `TMM_Gene_MutantWarRoar` | GeneDef | mutant war roar | Letting out an earth-shaking bellow, the super mutant floods its bloodstream with adrenaline while terrifying nearby human enemies. |
| `TMM_Gene_MutantBulkyConstraints` | GeneDef | bulky FEV physiology | Extreme FEV mutation leaves the carrier completely sterile and ravenous for calories (+35% hunger rate). |
| `TMM_Gene_GhoulRadHealing` | GeneDef | necrotic radiation absorption | Radiation stimulates a ghoul's necrotic tissue, rapidly knitting torn flesh and easing chronic pain. Standing on polluted ground or under to... |
| `TMM_Gene_GhoulGlowingPulse` | GeneDef | glowing one's pulse | Channeling accumulated nuclear energy, the ghoul unleashes a blinding green wave of radiation that mends nearby mutants and ghouls while sic... |
| `TMM_Gene_GhoulFeralRisk` | GeneDef | feral degeneration risk | Centuries of brain necrosis leave every ghoul walking a razor's edge between sanity and feral madness. Extreme mental breaks carry a 25% cha... |
| `TMM_Gene_LeviathanDevourMaw` | GeneDef | abyssal devouring maw | Unhinging its human disguise into a cavernous maw lined with serrated teeth, the Leviathan tears out massive chunks of flesh to instantly re... |
| `TMM_Gene_LeviathanShapeshiftMimic` | GeneDef | predatory DNA mimicry | By sampling a drop of a victim's blood or flesh, a Leviathan reshapes its cellular structure into a convincing duplicate of its prey's face ... |
| `TMM_Gene_LeviathanBoraxAllergy` | GeneDef | caustic borax sensitivity | Common sodium borate acts as a violent corrosive agent against Leviathan physiology, dealing +300% damage, stripping disguises, suppressing ... |
| `TMM_Angel` | XenotypeDef | heavenly angel | Soldiers of Heaven inhabiting human vessels: winged, with eyes of cold light. Calm to the point of coldness, hard to wound and quick to heal... |
| `TMM_Demon` | XenotypeDef | demon | Beings from below wearing human flesh: horned, tailed, with black or burning eyes. They shrug off fire and heat and are quick to violence. |
| `TMM_Ghoul` | XenotypeDef | wasteland ghoul | Humans ravaged by radiation who survived and stopped ageing. Their skin peels and their noses are gone, but they shrug off toxins and diseas... |
| `TMM_Leviathan` | XenotypeDef | leviathan | Primordial creatures of black ooze, older than angels and demons, that wear human vessels. They heal almost anything, hunger constantly and ... |
| `TMM_SuperMutant` | XenotypeDef | super mutant | Huge green mutants created by the Forced Evolutionary Virus (FEV). Exceptionally strong, tough and immune to toxins, though simple-minded an... |
| `TMM_Skin_FullColorChassis` | GeneDef | alloy finish | Unpigmented neutral multiplier so painted steel, composite plating, and glowing optics render in true colors. |
| `TMM_Skin_SynthGen2` | GeneDef | polymer skin | Weathered matte-grey synthetic rubber stretched over a Gen 2 synth frame. |
| `TMM_Head_SynthGen1` | GeneDef | android skull | An exposed Institute Gen 1 mechanical cranium with articulated jaw pistons and glowing optic lenses. |
| `TMM_Head_SynthGen2` | GeneDef | polymer cranium | A Gen 2 synthetic head covered in grey polymer skin with visible mechanical seams at the temples and jaw. |
| `TMM_Head_SynthGen3` | GeneDef | synthetic likeness | A biologically indistinguishable human head marked only by a hairline surgical seam at the temple and faint ocular rings. |
| `TMM_Head_RobotChassis` | GeneDef | optical sensor unit | A steel military sensor head with a central cyclops optic and telemetry vents, replaceable with specialized AI display modules. |
| `TMM_Body_SynthGen1` | GeneDef | skeletal endoskeleton | A lean, exposed Institute alloy endoskeleton with synthetic cabling and white composite chest plates. |
| `TMM_Body_RobotChassis` | GeneDef | armored robot chassis | A heavy, self-contained Assaultron-derived steel chassis with integrated plating and articulated limbs. |
| `TMM_Synth_NoFood` | GeneDef | internal power cell | Powered by a sealed micro-fusion cell rather than organic digestion. Completely removes the need for food. |
| `TMM_Chassis_NoApparel` | GeneDef | sealed alloy hull | This robotic chassis cannot wear human clothing or armor; its integrated steel hull provides all environmental and combat protection. |
| `TMM_Synth_MechanicalArmor` | GeneDef | composite endoskeleton | Reinforced steel struts and ceramic chest shells provide built-in ballistic and heat protection and dull pain feedback. |
| `TMM_Synth_LightPlating` | GeneDef | sub-dermal alloy frame | The underlying metal chassis beneath the polymer skin absorbs impacts better than human bone. |
| `TMM_Chassis_SteelArmor` | GeneDef | military chassis plating | Thick riveted steel armor built directly into the robot body, offering heavy protection without external gear. |
| `TMM_Synth_UncannyMachine` | GeneDef | robotic demeanor | Flat vocal synthesis and an exposed mechanical skull unsettle humans, heavily penalizing social persuasion. |
| `TMM_Synth_PolymerFace` | GeneDef | uncanny visage | Stiff synthetic features slightly hinder casual social rapport, though skilled communicators can overcome it. |
| `TMM_Synth_NeuralComponent` | GeneDef | synth neural component | An embedded Institute neural processor subtly enhances cognitive speed, research output, and emotional steadiness. |
| `TMM_Chassis_LogicCore` | GeneDef | analytical processor | Dedicated predictive and strategic co-processors accelerate research and steady decision-making under fire. |

После последнего — строка «значки готовы».
