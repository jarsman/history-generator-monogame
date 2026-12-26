# World format 0.16.0

<!-- Written by "historygen format docs". Do not edit it: change SchemaNotes.cs, or the texts in locale/. -->

A world is a folder that a game can read without this generator. `historygen generate 12345 worlds/12345` makes one.

| File | What is in it |
|---|---|
| `manifest.json` | What the world is and how it was made |
| `grid.bin` | The land, cell by cell |
| `world.histdb` | The history, a SQLite database with 32 tables |
| `defs/*.json` | The rules it was made with: peoples, biomes, goods and so on |

The words are not in the world. They are in `locale/en.po`, `zh_Hans.po` and `id.po` of this repository, by key.
All keys that can appear are in [world-format.json](world-format.json), for tools.

## How to read it

- **Ids.** A column that ends in `_figure_id` holds the `figure_id` of a row in `figure`, and so on for `_entity_id`, `_site_id`,
  `_event_id` and the others; `collection_id` is in `event_collection`. Columns with a kind next to them, such as `kind` and `ref_id`,
  point into the table that the kind names. Ids count from 1 and never point at nothing.
- **Keys.** A text such as `site.city` is a key. Look it up in a `.po` file to show it.
- **Years.** Year 1 is the first of the chronicle. Year 0 and those below it came before. The present is `calendar.now_year` in the manifest.
- **Names.** `name_slots` is JSON: `lang` is a language of `lang_word`, `slots` are two meanings, and `word` is the name as in life.
  Show `word` if it is there, else the two meanings by the text `name.pattern`.
- **Empty.** An empty value means "none" or "not yet": a figure without `death_year` is alive, and a realm without `ended_event_id` stands.
- **Numbers** are whole. There are no decimals anywhere.
- **Versions.** Before 1.0 a program reads only worlds with the same first two numbers of the format version. From 1.0 on, 1.1 and
  later only add tables, and columns at the end of a table. So a game made for 1.0 reads every 1.x world, if it asks for columns by name.

## manifest.json

What the world is and how it was made. It holds no date and no machine name.

| Member | Meaning |
|---|---|
| `calendar.backstory_years` | How many years the realms have behind them when the chronicle begins. |
| `calendar.chronicle_start_year` | The first year that was played out month by month. |
| `calendar.chronicle_years` | How many years were played out. |
| `calendar.note` | The calendar in words. |
| `calendar.now_year` | The present. Every table holds the world as it stands at the end of this year. |
| `content_hash` | "sha256:" and the hash of the grid and all tables. Two worlds with the same hash are the same. |
| `defs_versions` | The version of each file in defs/. |
| `format_version` | The version of this format. |
| `generator_version` | The version of the rules. The same seed and settings give the same world only within one version. |
| `grid` | How grid.bin is laid out: file, header_bytes, cell_bytes, compression, order and fields. |
| `parameters.land_percent` | How much of the world is land. |
| `parameters.temp_offset` | How much warmer than usual it is, in degrees Celsius. |
| `parameters.world_size` | Width and height in cells. |
| `seed` | The seed, as text, because some JSON readers round large numbers. |
| `world_size` | Width and height in cells. |
| `world_stats` | How much of everything there is, to show in a list of worlds. |

## grid.bin

grid.bin has a header of 24 bytes and then all cells, compressed with zstd. The header is "HGRD", the layout version (u16), the bytes of one cell (u16), width and height (u32 each), 1 for zstd (u8), 3 empty bytes and the size of the cells before compression (u32). All numbers are little-endian. The cell at x, y is number y * width + x.

| Byte | Type | Field | Meaning |
|---|---|---|---|
| 0 | s16 | `elevation` | Metres above the sea. In a lake it is the bed. |
| 2 | s8 | `temperature` | The mean of the year, in degrees Celsius. |
| 3 | u8 | `drainage` | How well water runs off, 0 to 100. |
| 4 | u16 | `rainfall` | Millimetres a year. |
| 6 | u16 | `river_flow` | Tenths of cubic metres a second. 0 is no river. |
| 8 | u16 | `biome_id` | The biome, as in defs/biomes.json. |
| 10 | u16 | `geology_id` | The rock, as in defs/geology.json. |
| 12 | u32 | `region_id` | The region. |
| 16 | u32 | `resource_mask` | Bit n is set if the resource with "bit": n in defs/resources.json is there. |
| 20 | u8 | `savagery` | How wild and dangerous it is, 0 to 100. |
| 21 | u8 | `strangeness` | How much magic is in the land, 0 to 100. |
| 22 | u8 | `fertility` | How well things grow, 0 to 100. |
| 23 | u8 | `flow_direction` | Where water flows next: 0 is north, then clockwise to 7, north-west. 255 is nowhere. |

## Tables

[artifact](#artifact), [cell_resource](#cell_resource), [cultivator](#cultivator), [dynasty](#dynasty), [entity](#entity), [entity_relation](#entity_relation), [event](#event), [event_cause](#event_cause), [event_collection](#event_collection), [event_participant](#event_participant), [figure](#figure), [figure_link](#figure_link), [forebear](#forebear), [holy_site](#holy_site), [lang_word](#lang_word), [market](#market), [position_held](#position_held), [realm_custom](#realm_custom), [realm_economy](#realm_economy), [realm_faith](#realm_faith), [realm_occupation](#realm_occupation), [realm_tech](#realm_tech), [region](#region), [site](#site), [site_occupation](#site_occupation), [site_output](#site_output), [site_snapshot](#site_snapshot), [species](#species), [story_seed](#story_seed), [story_seed_party](#story_seed_party), [territory_run](#territory_run), [trade_route](#trade_route)

### artifact

Relics and other famous things. One row for each `artifact_id`.

| Column | Holds | Meaning |
|---|---|---|
| `artifact_id` | number | The number of the artifact, from 1. |
| `type` | key | What it is. `artifact.banner`, `artifact.bow`, `artifact.chalice`, `artifact.circlet`, `artifact.crown`, `artifact.drum`, `artifact.hammer`, `artifact.helm`, `artifact.horn`, `artifact.mask`, `artifact.shield`, `artifact.spear`, `artifact.staff`, `artifact.sword` and 1 more |
| `materials_json` | JSON | A list with the key of what it is made of. |
| `quality` | number | How fine it is, 0 to 100. |
| `creator_figure_id` | id in [figure](#figure) | Who made it. Empty if it fell from heaven. |
| `created_event_id` | id in [event](#event) | How it came into the world. |
| `holder_kind` | key | What has it now: a person, a realm (entity) or a site. Empty if it is lost. `entity`, `figure`, `site` |
| `holder_id` | number | The id of the holder, in the table that holder_kind names. |
| `last_cell_x` | number | Where it was last seen, from the west. |
| `last_cell_y` | number | Where it was last seen, from the north. |
| `name_slots` | JSON | Its name. |

### cell_resource

What lies in the ground. grid.bin only says that it is there; this says how much. One row for each `cell_x` and `cell_y` and `resource_key`.

| Column | Holds | Meaning |
|---|---|---|
| `cell_x` | number | The cell, from the west. |
| `cell_y` | number | The cell, from the north. |
| `resource_key` | key | What it is, as in defs/resources.json. `fuel.coal`, `gem.emerald`, `gem.quartz`, `gem.ruby`, `gem.sapphire`, `mineral.clay`, `mineral.obsidian`, `mineral.salt`, `ore.copper`, `ore.gold`, `ore.iron`, `ore.silver`, `ore.tin` |
| `abundance` | number | How many units lie there. |

### cultivator

Everyone who walked the path of ascension. One row for each `figure_id`.

| Column | Holds | Meaning |
|---|---|---|
| `figure_id` | id in [figure](#figure) | Who it is. |
| `state_key` | key | Whether they still walk it, went mad, died or became a god. `cultivation.ascended`, `cultivation.dead`, `cultivation.mad`, `cultivation.walking` |
| `stage` | number | How far they came, 1 to 5. |
| `stage_key` | key | The name of that stage. `stage.breath`, `stage.core`, `stage.foundation`, `stage.soul`, `stage.threshold` |
| `talent` | number | 0 to 100. |
| `since_year` | number | The year they set out. |
| `master_figure_id` | id in [figure](#figure) | Who taught them. |
| `cell_x` | number | Their hermitage, from the west. |
| `cell_y` | number | Their hermitage, from the north. |
| `god_entity_id` | id in [entity](#entity) | The god they became. |
| `way_key` | key | How they want to ascend. `way.blood`, `way.incense`, `way.stillness`, `way.sword` |
| `school_entity_id` | id in [entity](#entity) | Their school, or the last one. |
| `canon_entity_id` | id in [entity](#entity) | The book they learn from. |

### dynasty

Ruling houses. One row for each `dynasty_id`.

| Column | Holds | Meaning |
|---|---|---|
| `dynasty_id` | number | The number of the house, from 1. |
| `entity_id` | id in [entity](#entity) | The realm it rules or ruled. |
| `founder_figure_id` | id in [figure](#figure) | Who founded it. |
| `name_slots` | JSON | Its name. |
| `founded_year` | number | The year it began. |
| `ended_year` | number | The year it lost its throne. Empty if it still rules. |
| `founded_event_id` | id in [event](#event) | How it began. Empty for the first house of a realm, which began with the realm. |

### entity

Groups and powers that act: realms, faiths, gods, bands of monsters, guilds, schools of ascension and their books. One row for each `entity_id`.

| Column | Holds | Meaning |
|---|---|---|
| `entity_id` | number | The number of the entity, from 1. |
| `type` | key | What kind of entity it is. entity.civilization is a realm and entity.canon a book of ascension. `entity.band`, `entity.canon`, `entity.civilization`, `entity.deity`, `entity.guild`, `entity.religion`, `entity.school` |
| `race_key` | key | The people of a realm, faith or god. For a band the kind of monster, for a school or book its way, for a guild its occupation. `band.goblins`, `band.spiders`, `band.trolls`, `band.undead`, `band.wolves`, `occupation.apothecary`, `occupation.armourer`, `occupation.banker`, `occupation.blacksmith`, `occupation.boatwright`, `occupation.bowyer`, `occupation.brewer`, `occupation.bronze_smith`, `occupation.carpenter` and 28 more |
| `parent_entity_id` | id in [entity](#entity) | The realm its people left, the faith it broke away from, the faith that prays to this god, or the school or book it comes from. |
| `name_slots` | JSON | Its name. |
| `values_json` | JSON | What is special about its type. A realm has what it holds dear, 0 to 100 each. A faith has "gods" (entity ids) and "piety". A god has "domain", and one who was mortal "mortal" (a figure), "replaced" (the god before) and "since" (a year). A band has "cell", "site" and "strength". A guild has "founder", "head" (its master) and "site". A school has "canon", "founder" and "head". A book has "author", "gift", "second" (another way) and "site" (where it lies, once nobody reads it). |
| `founded_event_id` | id in [event](#event) | How it began. |
| `ended_event_id` | id in [event](#event) | How it ended. Empty if it is still there. |
| `capital_site_id` | id in [site](#site) | The seat of a realm, also of a fallen one. |

### entity_relation

What two living realms think of each other. Each pair is there once, with the lower id first. One row for each `a_entity_id` and `b_entity_id`.

| Column | Holds | Meaning |
|---|---|---|
| `a_entity_id` | id in [entity](#entity) | One realm. |
| `b_entity_id` | id in [entity](#entity) | The other. |
| `standing` | number | From -100, hatred, to 100, close friends. |
| `since_year` | number | The year it last changed. |

### event

Everything that happened, in the order of time. One row for each `event_id`.

| Column | Holds | Meaning |
|---|---|---|
| `event_id` | number | The number of the event. A higher id never happened earlier. |
| `type` | key | What happened. See "Events". |
| `era` | number | 0 is the backstory, 1 the chronicle, 2 the origins of the peoples. |
| `year` | number | The year. 0 and below lie before the chronicle. |
| `month` | number | 1 to 12, or 0 if nobody knows any more. |
| `date_precision` | number | How well the date is known: 0 exactly, 1 to the decade, 2 to the century, 3 to the millennium. Round what you show to that. |
| `cell_x` | number | Where it happened, from the west. |
| `cell_y` | number | Where it happened, from the north. |
| `site_id` | id in [site](#site) | The site where it happened. |
| `params_json` | JSON | The details, as a flat object. See "Events". |
| `collection_id` | id in [event_collection](#event_collection) | The war it belongs to. |
| `importance` | number | 0 to 100. Below 40 is daily life; from 60 on, a realm remembers it. |

### event_cause

What led to what. An event can have more than one cause. One row for each `event_id` and `cause_event_id`.

| Column | Holds | Meaning |
|---|---|---|
| `event_id` | id in [event](#event) | The event that came of it. |
| `cause_event_id` | id in [event](#event) | The event that led to it. It is never later. |

### event_collection

Wars, with all that happened in them. One row for each `collection_id`.

| Column | Holds | Meaning |
|---|---|---|
| `collection_id` | number | The number of the war, from 1. |
| `type` | key | A war between realms or within one. `collection.civil_war`, `collection.war` |
| `name_slots` | JSON | Its name. |
| `start_year` | number | The year it began. |
| `end_year` | number | The year it ended. For a war that still goes on, the last year. |
| `outcome_key` | key | How it ended, or outcome.ongoing. ``, `outcome.attacker_won`, `outcome.conquest`, `outcome.defender_won`, `outcome.ongoing`, `outcome.realm_fell`, `outcome.rebels_lost`, `outcome.rebels_won`, `outcome.stalemate` |

### event_participant

Who and what an event is about. One row for each `event_id` and `role` and `kind` and `ref_id`.

| Column | Holds | Meaning |
|---|---|---|
| `event_id` | id in [event](#event) | The event. |
| `role` | key | The part they play in it. It is also the name of the place in the sentence. `ally`, `artifact`, `asker`, `attacker`, `band`, `beast`, `canon`, `child`, `civ`, `conqueror`, `culprit`, `dead`, `defender`, `disciple` and 51 more |
| `kind` | key | The table to look in: entity, figure, site, artifact, dynasty, species or forebear. `artifact`, `dynasty`, `entity`, `figure`, `forebear`, `site`, `species` |
| `ref_id` | number | The id in that table. |

### figure

People and great beasts, dead and alive. One row for each `figure_id`.

| Column | Holds | Meaning |
|---|---|---|
| `figure_id` | number | The number of the figure, from 1. |
| `race_key` | key | Their people, or what kind of beast it is. `creature.giant`, `creature.horror`, `creature.roc`, `creature.serpent`, `creature.wyrm`, `race.dwarf`, `race.elf`, `race.human`, `race.orc` |
| `sex` | key | The sex. Beasts have none. `sex.female`, `sex.male`, `sex.none` |
| `birth_year` | number | The year of birth. |
| `death_year` | number | The year of death. Empty if alive. |
| `death_event_id` | id in [event](#event) | How they died. |
| `name_slots` | JSON | Their name. |
| `traits_json` | JSON | Character and skills, 0 to 100 each: ambition, bravery, cruelty, greed, piety, skill_craft, skill_lore, skill_rule, skill_war. |
| `home_site_id` | id in [site](#site) | Where they live or lived. For a beast its lair. |
| `dynasty_id` | id in [dynasty](#dynasty) | Their ruling house, if any. |
| `entity_id` | id in [entity](#entity) | The realm they belong to, or belonged to when they died. |
| `goal_key` | key | What someone alive wants most. `goal.ascend`, `goal.avenge`, `goal.faith`, `goal.find_relic`, `goal.glory`, `goal.masterwork`, `goal.office`, `goal.reclaim_relic`, `goal.rule`, `goal.slay_beast`, `goal.wealth` |
| `goal_ref_kind` | key | What the goal is about: an artifact or an entity. `artifact`, `entity`, `figure` |
| `goal_ref_id` | number | The id of that. |
| `upbringing_key` | key | The way of life they grew up with. `livelihood.deep_farming`, `livelihood.farming`, `livelihood.fishing`, `livelihood.gathering`, `livelihood.herding`, `livelihood.hunting` |
| `occupation_key` | key | The work they learned. Empty for children, beasts and those of a ruling house. `occupation.apothecary`, `occupation.armourer`, `occupation.banker`, `occupation.blacksmith`, `occupation.boatwright`, `occupation.bowyer`, `occupation.brewer`, `occupation.bronze_smith`, `occupation.carpenter`, `occupation.castle_builder`, `occupation.clockmaker`, `occupation.crossbow_maker`, `occupation.farmer`, `occupation.fisher` and 30 more |

### figure_link

What people are to each other. Most links are there twice, once from each side. One row for each `figure_id` and `other_figure_id` and `link_type`.

| Column | Holds | Meaning |
|---|---|---|
| `figure_id` | id in [figure](#figure) | One person. |
| `other_figure_id` | id in [figure](#figure) | The other. |
| `link_type` | key | What the other is to the first: link.parent means that the other is the parent. `link.avenging`, `link.child`, `link.disciple`, `link.friend`, `link.master`, `link.parent`, `link.rival`, `link.spouse` |
| `start_year` | number | Since when. |
| `end_year` | number | Until when. Empty if it lasts. |
| `strength` | number | How strongly friends and rivals feel, 1 to 100. |
| `cause_event_id` | id in [event](#event) | What made it so. |

### forebear

The first pair of all, and the first hero of each people. One row for each `forebear_id`.

| Column | Holds | Meaning |
|---|---|---|
| `forebear_id` | number | The number of the forebear, from 1. |
| `species_id` | id in [species](#species) | What they were. |
| `sex` | key | The sex. `sex.female`, `sex.male` |
| `name_slots` | JSON | Their name. |
| `created_event_id` | id in [event](#event) | How they came into the world. |

### holy_site

Places that a faith holds sacred. One row for each `faith_entity_id` and `site_id`.

| Column | Holds | Meaning |
|---|---|---|
| `faith_entity_id` | id in [entity](#entity) | The faith. |
| `site_id` | id in [site](#site) | The place. |
| `reason_key` | key | Why it is sacred. `holy.ascension`, `holy.founding`, `holy.miracle`, `holy.saint` |
| `since_year` | number | Since when. |
| `event_id` | id in [event](#event) | What happened there. |

### lang_word

The words of the languages in this world, to say a name as its own people do. One row for each `lang_key` and `slot_key`.

| Column | Holds | Meaning |
|---|---|---|
| `lang_key` | key | The language. `lang.creature`, `lang.dwarf`, `lang.elf`, `lang.human`, `lang.orc` |
| `slot_key` | key | The meaning. `slot.anvil`, `slot.ash`, `slot.axe`, `slot.banner`, `slot.bear`, `slot.beard`, `slot.black`, `slot.blood`, `slot.bone`, `slot.bow`, `slot.bright`, `slot.broken`, `slot.claw`, `slot.crown` and 56 more |
| `word` | text | The word. |

### market

The market of each living realm at the end. One row for each `entity_id` and `good_key`.

| Column | Holds | Meaning |
|---|---|---|
| `entity_id` | id in [entity](#entity) | The realm. |
| `good_key` | key | The good. `fuel.coal`, `gem.emerald`, `gem.quartz`, `gem.ruby`, `gem.sapphire`, `good.food`, `mineral.clay`, `mineral.obsidian`, `mineral.salt`, `ore.copper`, `ore.gold`, `ore.iron`, `ore.silver`, `ore.tin` |
| `supply` | number | Units a year that it has, with what comes in by trade. |
| `demand` | number | Units a year that it needs. |
| `price` | number | Coins for one unit. |

### position_held

Thrones and offices. One row for each `figure_id` and `entity_id` and `position_key` and `start_year`.

| Column | Holds | Meaning |
|---|---|---|
| `figure_id` | id in [figure](#figure) | Who held it. |
| `entity_id` | id in [entity](#entity) | In which realm. |
| `position_key` | key | Which one. position.monarch, position.hold_lord, position.warden and position.warchief are thrones, by people; the others are offices. `position.champion`, `position.high_priest`, `position.hold_lord`, `position.marshal`, `position.monarch`, `position.regent`, `position.steward`, `position.warchief`, `position.warden` |
| `start_year` | number | Since when. |
| `end_year` | number | Until when. Empty if they still hold it. |

### realm_custom

The customs of each realm. One row for each `entity_id` and `facet`.

| Column | Holds | Meaning |
|---|---|---|
| `entity_id` | id in [entity](#entity) | The realm. |
| `facet` | key | What the custom is about. `facet.burial`, `facet.feast`, `facet.law`, `facet.livelihood` |
| `custom_key` | key | The custom. For facet.livelihood the way of life of most people. `custom.burial_boat`, `custom.burial_field`, `custom.burial_forest`, `custom.burial_horse`, `custom.burial_leaves`, `custom.burial_mound`, `custom.burial_seed`, `custom.burial_sky`, `custom.burial_spores`, `custom.burial_stone`, `custom.burial_tide`, `custom.burial_tree`, `custom.feast_blossom`, `custom.feast_boats` and 28 more |

### realm_economy

The books of each realm, one row a year. One row for each `entity_id` and `year`.

| Column | Holds | Meaning |
|---|---|---|
| `entity_id` | id in [entity](#entity) | The realm. |
| `year` | number | The year. |
| `treasury` | number | Coins in the treasury at the end of the year. |
| `income` | number | Coins that came in. |
| `expenses` | number | Coins that went out. |
| `population` | number | How many people it has. |

### realm_faith

What each realm believed, one row a year. One row for each `entity_id` and `year`.

| Column | Holds | Meaning |
|---|---|---|
| `entity_id` | id in [entity](#entity) | The realm. |
| `year` | number | The year. |
| `faith_entity_id` | id in [entity](#entity) | Its faith. |
| `devotion` | number | How devout it is, 0 to 100. |
| `favour` | number | How much its gods like it, 0 to 100. |

### realm_occupation

The work that is or was done in each realm. One row for each `entity_id` and `occupation_key`.

| Column | Holds | Meaning |
|---|---|---|
| `entity_id` | id in [entity](#entity) | The realm. |
| `occupation_key` | key | The occupation, as in defs/occupations.json. `occupation.apothecary`, `occupation.armourer`, `occupation.banker`, `occupation.blacksmith`, `occupation.boatwright`, `occupation.bowyer`, `occupation.brewer`, `occupation.bronze_smith`, `occupation.carpenter`, `occupation.castle_builder`, `occupation.clockmaker`, `occupation.crossbow_maker`, `occupation.farmer`, `occupation.fisher` and 30 more |
| `workers` | number | How many do it at the end. 0 if nobody does any more, or if the realm fell. |
| `since_year` | number | Since when. 0 is before the chronicle. |
| `end_year` | number | When the last ones gave it up. Empty if they did not. |
| `event_id` | id in [event](#event) | How it began there. If the realm always had it, how it began in the world, long before. |

### realm_tech

What each realm knows how to do. One row for each `entity_id` and `tech_key`.

| Column | Holds | Meaning |
|---|---|---|
| `entity_id` | id in [entity](#entity) | The realm. |
| `tech_key` | key | The craft. `tech.academies`, `tech.astronomy`, `tech.banking`, `tech.blast_furnace`, `tech.bronze_casting`, `tech.canals`, `tech.castles`, `tech.clockwork`, `tech.coinage`, `tech.compass`, `tech.crop_rotation`, `tech.crossbow`, `tech.deep_shafts`, `tech.fine_glass` and 12 more |
| `year` | number | Since when. 0 is before the chronicle. |
| `means_key` | key | How it came to know it. `means.captured`, `means.discovered`, `means.inherited`, `means.learned`, `means.start` |
| `event_id` | id in [event](#event) | When it learned it. |
| `source_entity_id` | id in [entity](#entity) | The realm it learned it from. |

### region

Stretches of land or water with one climate and one name. One row for each `region_id`.

| Column | Holds | Meaning |
|---|---|---|
| `region_id` | number | The number of the region, as in grid.bin. |
| `name_slots` | JSON | Its name. Unlike all others it is a list: two meanings, and then the word if it has one. |
| `biome_id` | number | The biome, as in defs/biomes.json. |
| `cell_count` | number | How many cells it has. |
| `bounds_json` | JSON | The cells it lies between: [west, north, east, south]. |

### site

Towns, ruins and lairs. One row for each `site_id`.

| Column | Holds | Meaning |
|---|---|---|
| `site_id` | number | The number of the site, from 1. |
| `owner_entity_id` | id in [entity](#entity) | The realm that holds it. Empty for a ruin or a lair. |
| `cell_x` | number | The cell, from the west. |
| `cell_y` | number | The cell, from the north. |
| `type` | key | What it is or was. site.lair is the home of a great beast. `site.camp`, `site.city`, `site.forest_retreat`, `site.fortress`, `site.hamlet`, `site.lair`, `site.mine_hall`, `site.monastery`, `site.tower`, `site.town`, `site.village` |
| `state` | key | How it fares now. `state.abandoned`, `state.declining`, `state.occupied`, `state.ruined`, `state.thriving` |
| `population_json` | JSON | How many live there, by people. |
| `founded_event_id` | id in [event](#event) | How it began. |
| `ruined_event_id` | id in [event](#event) | What left it in ruins. |
| `layout_seed` | number | A random number of its own, for a game that draws a map of it. It never changes. |
| `theme_key` | key | What it should look like: its kind, or whose ruin it is, or whose lair. `theme.camp`, `theme.city`, `theme.forest_retreat`, `theme.fortress`, `theme.hamlet`, `theme.lair_giant`, `theme.lair_horror`, `theme.lair_roc`, `theme.lair_serpent`, `theme.lair_wyrm`, `theme.mine_hall`, `theme.monastery`, `theme.ruin_dwarf`, `theme.ruin_elf` and 5 more |
| `name_slots` | JSON | Its name. |
| `livelihood_key` | key | How its people get their food. `livelihood.deep_farming`, `livelihood.farming`, `livelihood.fishing`, `livelihood.gathering`, `livelihood.herding`, `livelihood.hunting` |

### site_occupation

How many do each kind of work in a site, at the end. Half of all people work. One row for each `site_id` and `occupation_key`.

| Column | Holds | Meaning |
|---|---|---|
| `site_id` | id in [site](#site) | The site. |
| `occupation_key` | key | The occupation. `occupation.apothecary`, `occupation.armourer`, `occupation.banker`, `occupation.blacksmith`, `occupation.boatwright`, `occupation.bowyer`, `occupation.brewer`, `occupation.bronze_smith`, `occupation.carpenter`, `occupation.castle_builder`, `occupation.clockmaker`, `occupation.crossbow_maker`, `occupation.farmer`, `occupation.fisher` and 30 more |
| `workers` | number | How many do it. |

### site_output

What each site makes in a year, at the end. One row for each `site_id` and `good_key`.

| Column | Holds | Meaning |
|---|---|---|
| `site_id` | id in [site](#site) | The site. |
| `good_key` | key | The good. `fuel.coal`, `gem.emerald`, `gem.quartz`, `gem.ruby`, `gem.sapphire`, `good.food`, `mineral.clay`, `mineral.obsidian`, `mineral.salt`, `ore.copper`, `ore.gold`, `ore.iron`, `ore.silver`, `ore.tin` |
| `amount` | number | Units a year. |

### site_snapshot

How each site fared, one row a year. One row for each `site_id` and `year`.

| Column | Holds | Meaning |
|---|---|---|
| `site_id` | id in [site](#site) | The site. |
| `year` | number | The year. 0 is how the chronicle began. |
| `population` | number | How many lived there. |
| `wealth` | number | 0 to 100. |
| `owner_entity_id` | id in [entity](#entity) | The realm that held it then. |

### species

The tree of the peoples, from the first pair on. One row for each `species_id`.

| Column | Holds | Meaning |
|---|---|---|
| `species_id` | number | The number of the species, from 1. |
| `parent_species_id` | id in [species](#species) | The one it comes from. Empty for the first. |
| `race_key` | key | The people of today that it is. Empty for one that is gone. `race.dwarf`, `race.elf`, `race.human`, `race.orc` |
| `name_slots` | JSON | Its name. Empty for the peoples of today, whose name is that of the race. |
| `shaper_entity_id` | id in [entity](#entity) | The god that made it what it is. |
| `region_id` | id in [region](#region) | Where it began. |
| `cell_x` | number | Where it began, from the west. |
| `cell_y` | number | Where it began, from the north. |
| `biome_key` | key | The land it was shaped by. `biome.desert`, `biome.glacier`, `biome.grassland`, `biome.jungle`, `biome.mountain`, `biome.savanna`, `biome.shrubland`, `biome.swamp`, `biome.taiga`, `biome.temperate_forest`, `biome.temperate_rainforest`, `biome.tundra` |
| `change_key` | key | What became different. `change.biome.desert`, `change.biome.glacier`, `change.biome.grassland`, `change.biome.jungle`, `change.biome.mountain`, `change.biome.savanna`, `change.biome.shrubland`, `change.biome.swamp`, `change.biome.taiga`, `change.biome.temperate_forest`, `change.biome.temperate_rainforest`, `change.biome.tundra`, `change.race.dwarf`, `change.race.elf` and 2 more |
| `emerged_year` | number | When it began. |
| `emerged_event_id` | id in [event](#event) | How it began. |
| `ended_year` | number | When it was gone. Empty for the peoples of today. |
| `ended_event_id` | id in [event](#event) | What became of it. |

### story_seed

Open tensions, for a game to tell a story from. See "Story seeds". One row for each `story_seed_id`.

| Column | Holds | Meaning |
|---|---|---|
| `story_seed_id` | number | The number of the seed, from 1. |
| `type` | key | What it is about. `seed.beast_hoard`, `seed.beast_threat`, `seed.blood_feud`, `seed.border_dispute`, `seed.heaven_challenger`, `seed.lost_relic`, `seed.mad_cultivator`, `seed.ongoing_war`, `seed.personal_feud`, `seed.religious_split`, `seed.rival_claimant`, `seed.stolen_relic` |
| `importance` | number | 0 to 100. |
| `cause_event_id` | id in [event](#event) | Where it comes from. |
| `params_json` | JSON | The details. "cell_x" and "cell_y" say where a lost relic lies. |
| `era` | number | 0 if it was there when the chronicle began, 1 if it was open at its end. |
| `status` | key | Whether it is still open. `seed_status.open`, `seed_status.resolved` |
| `resolved_event_id` | id in [event](#event) | What settled it. |
| `resolved_year` | number | When that was. |
| `outcome_key` | key | How it was settled. `outcome.beast_slain`, `outcome.claim_renounced`, `outcome.claimant_crowned`, `outcome.claimant_died`, `outcome.new_faith_prevailed`, `outcome.old_faith_restored`, `outcome.realm_fell`, `outcome.relic_found`, `outcome.relic_returned`, `outcome.site_lost`, `outcome.site_returned` |

### story_seed_party

Who and what a story seed is about. One row for each `story_seed_id` and `role` and `kind` and `ref_id`.

| Column | Holds | Meaning |
|---|---|---|
| `story_seed_id` | id in [story_seed](#story_seed) | The seed. |
| `role` | key | The part they play in it. `artifact`, `attacker`, `avenger`, `beast`, `challenger`, `civ`, `claimant`, `defender`, `enemy`, `faith`, `figure`, `god`, `holder`, `old_faith` and 5 more |
| `kind` | key | The table to look in, as in event_participant. `artifact`, `collection`, `entity`, `figure`, `site` |
| `ref_id` | number | The id in that table. |

### territory_run

Which land belongs to which realm at the end, as stretches from west to east. One row for each `cell_y` and `x0`.

| Column | Holds | Meaning |
|---|---|---|
| `entity_id` | id in [entity](#entity) | The realm. |
| `cell_y` | number | The row of cells, from the north. |
| `x0` | number | The first cell. |
| `x1` | number | The last cell, which belongs to it too. |

### trade_route

Goods that go from one realm to another. One row for each `trade_route_id`.

| Column | Holds | Meaning |
|---|---|---|
| `trade_route_id` | number | The number of the route, from 1. |
| `from_entity_id` | id in [entity](#entity) | The realm that sells. |
| `to_entity_id` | id in [entity](#entity) | The realm that buys. |
| `from_site_id` | id in [site](#site) | Where the good comes from. |
| `to_site_id` | id in [site](#site) | Where it is sold. |
| `good_key` | key | The good. `fuel.coal`, `gem.emerald`, `gem.quartz`, `gem.ruby`, `gem.sapphire`, `good.food`, `mineral.clay`, `mineral.obsidian`, `mineral.salt`, `ore.copper`, `ore.gold`, `ore.iron`, `ore.silver`, `ore.tin` |
| `volume` | number | Units a year, in the last year. |
| `start_year` | number | Since when. |
| `end_year` | number | Until when. Empty if it is still open. |
| `opened_event_id` | id in [event](#event) | How it began. |
| `closed_event_id` | id in [event](#event) | How it ended. |

## From an event to a sentence

An event holds no text, only its type, those who took part and some details. In C# one call makes the sentence:

```csharp
WorldPackage world = WorldPackageFolder.Read("worlds/12345");
var facts = new Facts(world.Tables);
var book = new LegendBook(facts, HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(File.ReadAllText("locale/en.po")));
foreach (Fact e in facts.Events(minImportance: 60))
{
    Console.WriteLine(book.Tell(e));
}
```

In another language, do this:

1. Take the text whose key is the `type`. If the details have a `variant`, add a dot and the variant to the key. If they have a
   `how_key`, add a dot and what comes after the first dot in it. For `event.figure_born` without a `parent2`, add `.one_parent`,
   or `.no_parent` if there is no `parent` either. For `event.embezzlement_discovered` with an `amount` of 0, add `.in_time`.
2. Fill each place in braces that is a role with the name of that participant. Realms, sites, houses, wars and some others are
   shown with their kind, by texts such as `civform.kingdom` and `siteform.town`: "the Kingdom of Halavia".
3. Fill `{site}` with the site of the event and `{war}` with its collection, unless a role has that name.
4. Fill each place that is a detail. For `position_key` the place is `{position}`, and what goes into it is the text of the key,
   with its own places filled in the same way. For `region_id` it is `{region}`, the name of that region.
5. Fill `{date}` from `year`, `month` and `date_precision`, with the texts that begin with `date.`.

For example, the world 12345 has this event: `event.appointed`, `event_id` 252, `year` 1, `month` 1, `params_json` `{"position_key":"position.steward"}`.

| Role | Kind | Id |
|---|---|---|
| `figure` | figure | 41 |
| `ruler` | figure | 39 |
| `civ` | entity | 3 |

- `en`: {date}, {ruler} made {figure} {position} of {civ}.  
  In year 1, month 1, Morka made Uruk steward of the Harkan Clans.
- `zh_Hans`: {date}，{ruler}任命{figure}为{civ}的{position}。  
  第1年1月，Morka任命Uruk为Harkan部族的司库。
- `id`: {date}, {ruler} mengangkat {figure} menjadi {position} {civ}.  
  Pada tahun 1 bulan 1, Morka mengangkat Uruk menjadi bendahara Suku Harkan.

## Events

What each type of event says in English, who takes part in it, and its details in `params_json`. "Maybe" marks what is not always there.

### event.alliance_broken

- {date}, the alliance between {party_a} and {party_b} broke.

Roles: `party_a` (entity); `party_b` (entity).  
Era: 1.

### event.alliance_formed

- {date}, the marriage of {figure} and {spouse} bound {party_a} and {party_b} in alliance.

Roles: `figure` (figure); `party_a` (entity); `party_b` (entity); `spouse` (figure).  
Era: 0, 1.

### event.alliance_sworn

- {date}, {party_a} and {party_b} swore an alliance.

Roles: `party_a` (entity); `party_b` (entity).  
Era: 1.

### event.ambition

- {date}, {figure} of {civ} set out to {goal}.

Roles: `civ` (entity); `figure` (figure).  
Details: `goal_key` (key: `goal.faith`, `goal.glory`, `goal.masterwork`, `goal.office`, `goal.wealth`).  
Era: 1.

### event.appointed

- {date}, {ruler} made {figure} {position} of {civ}.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Details: `position_key` (key: `position.champion`, `position.high_priest`, `position.marshal`, `position.steward`).  
Era: 1.

### event.artifact_buried

- {date}, {artifact} was buried with {figure} at {site}.

Roles: `artifact` (artifact); `figure` (figure); `site` (site).  
Era: 0, 1.

### event.artifact_created

- {date}, {figure} made {artifact}, a {artifact_type} of {material}, at {site}.

Roles: `artifact` (artifact); `figure` (figure); `site` (site).  
Details: `artifact_type_key` (key: `artifact.banner`, `artifact.bow`, `artifact.chalice`, `artifact.circlet`, `artifact.crown`, `artifact.drum`, `artifact.hammer`, `artifact.helm`, `artifact.horn`, `artifact.mask`, `artifact.shield`, `artifact.spear`, `artifact.staff`, `artifact.sword` and 1 more); `material_key` (key: `material.bone`, `material.gold`, `material.hide`, `material.iron`, `material.silk`, `material.silver`, `material.stone`, `material.wood`).  
Era: 0, 1.

### event.artifact_found

- {date}, {figure} found {artifact} at {site}.
- `wilds`: {date}, {figure} found {artifact} in the wilds.
- `settlers`: {date}, settlers of {civ} dug up {artifact} in {site}.

Roles: `artifact` (artifact); `civ` (maybe entity); `figure` (maybe figure); `site` (maybe site).  
Details: `variant` (maybe key: `settlers`, `wilds`).  
Era: 1.

### event.artifact_gifted

- {date}, {giver} gave {artifact} to {receiver}.

Roles: `artifact` (artifact); `giver` (figure); `receiver` (figure).  
Era: 1.

### event.artifact_inherited

- {date}, {artifact} passed from {from} to {figure}.
- `realm`: {date}, after the death of {from}, {artifact} went to the treasury of {civ}.

Roles: `artifact` (artifact); `civ` (maybe entity); `figure` (maybe figure); `from` (figure).  
Details: `variant` (maybe key: `realm`).  
Era: 1.

### event.artifact_lost

- {date}, {artifact} was lost in the ruins of {site}.

Roles: `artifact` (artifact); `site` (site).  
Era: 0, 1.

### event.artifact_lost_battle

- {date}, {artifact} was lost on the battlefield at {site} when {figure} fell.

Roles: `artifact` (artifact); `figure` (figure); `site` (site).  
Era: 0, 1.

### event.artifact_recovered

- {date}, {figure} took {artifact} back for {civ}.

Roles: `artifact` (artifact); `civ` (entity); `figure` (figure); `victim` (maybe entity).  
Era: 1.

### event.artifact_stolen

- {date}, {thief} carried off {artifact} from {victim}.

Roles: `artifact` (artifact); `thief` (entity or figure); `victim` (entity or figure).  
Era: 0, 1.

### event.ascended

- {date}, {figure}, born a mortal of {site}, overthrew {old_god} and took the throne of the god of {domain}.

Roles: `figure` (figure); `god` (entity); `old_god` (entity); `site` (site).  
Details: `domain_key` (key: `domain.death`, `domain.forge`, `domain.harvest`, `domain.healing`, `domain.hearth`, `domain.stars`, `domain.storm`, `domain.war`, `domain.wild`).  
Era: 1.

### event.assassinated

- {date}, {figure} was murdered, and no one ever learned by whose hand.

Roles: `civ` (entity); `figure` (figure).  
Era: 0.

### event.band_destroyed

- {date}, {figure} led {civ} against {band} and wiped them out.
- `no_leader`: {date}, {civ} hunted down {band} and wiped them out.
- `cultivator`: {date}, {figure} came down from the hermitage alone and wiped out {band}.

Roles: `band` (entity); `civ` (maybe entity); `figure` (maybe figure).  
Details: `variant` (maybe key: `cultivator`, `no_leader`).  
Era: 1.

### event.band_gathered

- {date}, {band} gathered in the wild.
- `wild`: {date}, {band} gathered in the wild.
- `nest`: {date}, {band} made a nest in the ruins of {site}.

Roles: `band` (entity); `site` (maybe site).  
Details: `variant` (key: `nest`, `wild`).  
Era: 1.

### event.band_hunt_failed

- {date}, {figure} led {civ} against {band} but was driven back.
- `repulsed`: {date}, {figure} led {civ} against {band} but was driven back.
- `repulsed_no_leader`: {date}, {civ} sent warriors against {band} but they were driven back.

Roles: `band` (entity); `civ` (entity); `figure` (maybe figure).  
Details: `variant` (key: `repulsed`, `repulsed_no_leader`).  
Era: 1.

### event.band_raid

- {date}, {band} raided {site} of {civ} and killed {dead}.

Roles: `band` (entity); `civ` (entity); `site` (site).  
Details: `dead` (number).  
Era: 1.

### event.battle

- {date}, {victor} defeated {loser} at {site}, and {casualties} fell.

Roles: `loser` (entity); `site` (site); `victor` (entity).  
Details: `casualties` (number).  
Era: 0, 1.

### event.beast_arrived

- {date}, {beast} made its lair at {site}.

Roles: `beast` (figure); `site` (site).  
Details: `creature_key` (key: `creature.giant`, `creature.horror`, `creature.roc`, `creature.serpent`, `creature.wyrm`).  
Era: 0.

### event.beast_attack

- {date}, {beast} attacked {site} and killed {deaths}.

Roles: `beast` (figure); `civ` (entity); `site` (site).  
Details: `deaths` (number).  
Era: 0, 1.

### event.beast_awakened

- {date}, {beast} awoke in the deep wild and made its lair at {site}.

Roles: `beast` (figure); `site` (site).  
Details: `creature_key` (key: `creature.giant`, `creature.horror`, `creature.roc`, `creature.serpent`, `creature.wyrm`).  
Era: 1.

### event.beast_slain

- {date}, {hero} slew {figure} at {site}.

Roles: `figure` (figure); `hero` (figure).  
Era: 0, 1.

### event.befriended

- {date}, {figure} and {other} became sworn friends.

Roles: `figure` (figure); `other` (figure).  
Era: 1.

### event.blackmail

- `silver`: {date}, {figure} named a price for silence, and {target} paid it, and went on paying.
- `office`: {date}, {figure} told {target} what silence would cost. The next morning {target} gave up the office of {position} of {civ}.
- `seat`: {date}, {figure} told {target} what silence would cost: the office of {position} of {civ}.

Roles: `civ` (entity); `figure` (figure); `target` (figure).  
Details: `position_key` (maybe key: `position.champion`, `position.high_priest`, `position.marshal`, `position.steward`); `variant` (key: `office`, `seat`, `silver`).  
Era: 1.

### event.blackmail_ended

- {date}, {figure} asked {target} for no more silver. By then nobody knew either of them as well as the other did, and they had become friends.

Roles: `figure` (figure); `target` (figure).  
Era: 1.

### event.blood_cultivator_slain

- {date}, {slayer} of {civ} hunted down {figure} at {site} for the blood that was taken.

Roles: `civ` (entity); `figure` (figure); `slayer` (figure).  
Era: 1.

### event.blood_harvest

- {date}, {figure} came to {site} in {civ} for blood, and left {dead} dead.

Roles: `civ` (entity); `figure` (figure); `site` (site).  
Details: `dead` (number).  
Era: 1.

### event.breakthrough

- {date}, in a hermitage near {site}, {figure} broke through to the stage of {stage}.
- `price`: {date}, in a hermitage near {site}, {figure} broke through to the stage of {stage}. {price}

Roles: `figure` (figure); `left` (maybe figure); `site` (site).  
Details: `price_key` (maybe key: `price.faith`, `price.joy`, `price.mercy`, `price.tie`); `stage_key` (key: `stage.core`, `stage.foundation`, `stage.soul`, `stage.threshold`); `variant` (maybe key: `price`).  
Era: 1.

### event.breakthrough_failed

- {date}, {figure} reached for the stage of {stage} near {site} and failed; years of work were lost.

Roles: `figure` (figure); `site` (site).  
Details: `stage_key` (key: `stage.core`, `stage.foundation`, `stage.soul`, `stage.threshold`).  
Era: 1.

### event.burial_quarrel

- `forbidden`: {date}, {figure} wanted to bury {dead} as they do where {custom}. {other} would not allow it.
- `stolen`: {date}, {other} would not let {figure} bury {dead} as they do where {custom}. {figure} took the body away by night and did it alone.

Roles: `civ` (entity); `dead` (figure); `figure` (figure); `other` (figure).  
Details: `custom_key` (key: `custom.burial_boat`, `custom.burial_field`, `custom.burial_forest`, `custom.burial_horse`, `custom.burial_leaves`, `custom.burial_mound`, `custom.burial_seed`, `custom.burial_sky`, `custom.burial_spores`, `custom.burial_stone`, `custom.burial_tide`, `custom.burial_tree`); `variant` (key: `forbidden`, `stolen`).  
Era: 1.

### event.came_of_age

- {date}, {figure} of {dynasty} came of age.

Roles: `dynasty` (dynasty); `figure` (figure).  
Era: 1.

### event.canon_found

- `lost`: {date}, {figure} found {canon} near {site}, {years} years after its last reader.
- `ancient`: {date}, {figure} found {canon} at {site}, a book that lived on in old songs.

Roles: `canon` (entity); `figure` (figure); `site` (site).  
Details: `variant` (key: `ancient`, `lost`); `way_key` (key: `way.blood`, `way.incense`, `way.stillness`, `way.sword`); `years` (number).  
Era: 1.

### event.canon_lost

- {date}, nobody was left who could read {canon}; it stayed behind near {site}, where {figure} had last opened it.

Roles: `canon` (entity); `figure` (figure); `site` (site).  
Era: 1.

### event.canon_remembered

- `single`: {date}, old songs told of {canon}, a book that led to heaven by {way}: {gift}. It had been lost at {site}.
- `joined`: {date}, old songs told of {canon}, a book that joined {way} with {second}: {gift}. It had been lost at {site}.

Roles: `canon` (entity); `site` (site).  
Details: `gift_key` (key: `gift.fierce`, `gift.steady`, `gift.swift`); `second_key` (maybe key: `way.blood`, `way.incense`, `way.sword`); `variant` (key: `joined`, `single`); `way_key` (key: `way.blood`, `way.incense`, `way.stillness`, `way.sword`).  
Era: 1.

### event.canon_taught

- {date}, {school} began to teach from {canon}, which {figure} had brought.

Roles: `canon` (entity); `figure` (figure); `school` (entity).  
Era: 1.

### event.canon_written

- `single`: {date}, near {site}, {figure} found a new road on {way} and wrote it down as {canon}: {gift}.
- `joined`: {date}, near {site}, {figure} joined {way} with {second}, and wrote {canon}: {gift}.

Roles: `canon` (entity); `figure` (figure); `old_canon` (maybe entity); `site` (site).  
Details: `gift_key` (key: `gift.fierce`, `gift.steady`, `gift.swift`); `second_key` (maybe key: `way.blood`, `way.incense`, `way.sword`); `variant` (key: `joined`, `single`); `way_key` (key: `way.blood`, `way.incense`, `way.stillness`, `way.sword`).  
Era: 1.

### event.capital_moved

- {date}, {civ} moved the seat of the realm to {site}.

Roles: `civ` (entity); `site` (site).  
Era: 1.

### event.cast_down

- {date}, {god} cast {figure} back down to {site}, broken but alive.

Roles: `figure` (figure); `god` (entity); `site` (site).  
Era: 1.

### event.challenged

- {date}, {figure} challenged {target} to single combat.
- `champion`: {date}, {figure} challenged {target}, the champion, for the title.

Roles: `figure` (figure); `target` (figure).  
Details: `variant` (maybe key: `champion`).  
Era: 1.

### event.civ_collapsed

- {date}, {civ} fell apart after {cause}.

Roles: `civ` (entity).  
Details: `cause_key` (key: `cause.collapse_beast`, `cause.collapse_civil_war`, `cause.collapse_famine`, `cause.collapse_plague`, `cause.decline`).  
Era: 0, 1.

### event.civ_conquered

- {date}, {conqueror} conquered {civ}, and the realm was no more.

Roles: `civ` (entity); `conqueror` (entity).  
Era: 0, 1.

### event.civ_founded

- {date}, {race} founded {civ} and made {site} its seat.

Roles: `civ` (entity); `faith` (entity); `site` (site).  
Details: `race_key` (key: `race.dwarf`, `race.elf`, `race.human`, `race.orc`).  
Era: 0.

### event.civ_seceded

- `restored`: {date}, {figure}, heir of the old rulers, threw off the yoke of {from} and raised {civ} again at {site}.
- `new`: {date}, {figure} threw off the yoke of {from} and founded {civ}, with its seat at {site}.
- `province`: {date}, {figure}, who governed {site} for {from}, would no longer bow to its throne and founded {civ}.

Roles: `civ` (entity); `figure` (figure); `from` (entity); `site` (site).  
Details: `variant` (key: `new`, `province`, `restored`).  
Era: 1.

### event.civ_settled

- `wild`: {date}, {figure} led settlers out of {from} into the wild and founded {civ} at {site}.
- `ruin`: {date}, {figure} led settlers out of {from} to the ruins of {site} and founded {civ} there.

Roles: `civ` (entity); `figure` (figure); `from` (entity); `site` (site).  
Details: `variant` (key: `ruin`, `wild`).  
Era: 1.

### event.claim_renounced

- {date}, {figure} gave up the claim to rule {civ}.

Roles: `civ` (entity); `figure` (figure).  
Era: 1.

### event.colony_founded

- {date}, settlers from {from_site} founded {site} for {civ}.

Roles: `civ` (entity); `from_site` (site); `site` (site).  
Era: 1.

### event.confessed

- `murder`: {date}, {figure} paid no more, went to the court of {civ}, and confessed to the murder of {victim}.
- `theft`: {date}, {figure} paid no more, went to the court of {civ}, and confessed to having robbed it.
- `lie`: {date}, {figure} paid no more, went to the court of {civ}, and confessed to the lie about {victim}.

Roles: `civ` (entity); `figure` (figure); `victim` (entity or figure).  
Details: `variant` (key: `lie`, `theft`).  
Era: 1.

### event.conversion

- {date}, {civ} turned from {old_faith} to {faith}.

Roles: `civ` (entity); `faith` (entity); `old_faith` (entity).  
Era: 1.

### event.cultivator_mad

- {date}, {figure} reached for the stage of {stage} near {site} and came back mad.

Roles: `figure` (figure); `site` (site).  
Details: `stage_key` (key: `stage.core`, `stage.soul`, `stage.threshold`).  
Era: 1.

### event.cultivator_rampage

- {date}, the mad {figure} fell upon {site} in {civ}; {dead} died.

Roles: `civ` (entity); `figure` (figure); `site` (site).  
Details: `dead` (number).  
Era: 1.

### event.curse_borne

- {date}, {dynasty} came to rule {civ}. It counted {traitor} among its ancestors, and with the blood came the old curse: "{curse}"

Roles: `civ` (entity); `dynasty` (dynasty); `traitor` (forebear).  
Details: `curse_key` (key: `curse.hunger`, `curse.no_bed`, `curse.own_kin`).  
Era: 0, 1.

### event.curse_death

- `horse`: {date}, {figure} rode out on a quiet morning and was thrown by a horse that had never thrown anyone. No ruler of {dynasty} dies in bed.
- `river`: {date}, {figure} drowned in water that came no higher than the knee. No ruler of {dynasty} dies in bed.
- `stair`: {date}, {figure} left the sickbed at night, nobody knows why, and was found at the foot of the stairs. No ruler of {dynasty} dies in bed.
- `lightning`: {date}, lightning struck {figure} under a clear sky. No ruler of {dynasty} dies in bed.
- `hunt`: {date}, an arrow meant for a deer killed {figure}, and nobody could say who had shot it. No ruler of {dynasty} dies in bed.

Roles: `civ` (entity); `dynasty` (dynasty); `figure` (figure).  
Details: `variant` (key: `horse`, `hunt`, `lightning`, `river`, `stair`).  
Era: 1.

### event.curse_defied

- {date}, {figure} had the stone of {hero} broken up for paving, to show that nobody in {dynasty} fears a curse.

Roles: `civ` (entity); `dynasty` (dynasty); `figure` (figure); `hero` (forebear).  
Era: 1.

### event.curse_ended

- {date}, the last of {dynasty} was gone, and the curse of {hero} had nobody left to follow.

Roles: `dynasty` (dynasty); `hero` (forebear).  
Era: 1.

### event.curse_hunger

- {date}, the old people of {civ} said what nobody dared to tell {figure}: the granaries were empty because of what {traitor} had done.

Roles: `civ` (entity); `figure` (figure); `traitor` (forebear).  
Era: 1.

### event.curse_returned

- {date}, what had been sworn to lift the curse was worth nothing any more. {figure} had broken the oath as {traitor} did, and the words of {hero} came back to {dynasty}: "{curse}"

Roles: `civ` (entity); `dynasty` (dynasty); `figure` (figure); `hero` (forebear); `traitor` (forebear).  
Details: `curse_key` (key: `curse.hunger`, `curse.no_bed`, `curse.own_kin`).  
Era: 1.

### event.curse_whisper

- {date}, {figure} dreamed of a knife and of {ruler}, as the curse on {dynasty} had foretold, and from that night on wanted the throne.

Roles: `civ` (entity); `dynasty` (dynasty); `figure` (figure); `ruler` (figure).  
Era: 1.

### event.cursed

- {date}, with a last breath {hero} called on {god} and cursed {traitor}: "{curse}"

Roles: `god` (entity); `hero` (forebear); `traitor` (forebear).  
Details: `curse_key` (key: `curse.hunger`, `curse.no_bed`, `curse.own_kin`).  
Era: 2.

### event.deed_in_battle

- {date}, {figure} fought with great distinction for {civ} at {site}.

Roles: `civ` (entity); `figure` (figure).  
Era: 1.

### event.defected

- {date}, during {war}, {figure} betrayed {from} and went over to {civ}.

Roles: `civ` (entity); `figure` (figure); `from` (entity).  
Era: 1.

### event.deposed

- {date}, {usurper} deposed {figure} and took power in {civ}; {figure} fled into exile.

Roles: `civ` (entity); `figure` (figure); `usurper` (figure).  
Era: 1.

### event.desecrated

- {date}, {attacker} desecrated {site}, holy to {faith}, and its gods were angered.

Roles: `attacker` (entity); `faith` (entity); `site` (site).  
Era: 1.

### event.died_in_battle

- {date}, {figure} fell in battle against {enemy} at {site}.

Roles: `enemy` (entity); `figure` (figure); `site` (site).  
Era: 0, 1.

### event.disaster

- `earthquake`: {date}, a {severity} earthquake shook {site} in {civ}; {deaths} died.
- `eruption`: {date}, the fire-mountain above {site} in {civ} woke in a {severity} eruption; ash and fire killed {deaths}.
- `flood`: {date}, a {severity} flood swept through {site} in {civ}; {deaths} drowned.
- `drought`: {date}, a {severity} drought fell on {civ}, beginning around {site}; the fields cracked and {deaths} starved.
- `storm`: {date}, a {severity} storm came in from the sea over {site} in {civ}; {deaths} died.
- `wildfire`: {date}, a {severity} wildfire burned the forests around {site} in {civ}; {deaths} died.

Roles: `civ` (entity); `site` (site).  
Details: `deaths` (number); `severity_key` (key: `severity.great`, `severity.small`, `severity.terrible`); `variant` (key: `drought`, `earthquake`, `eruption`, `flood`, `storm`, `wildfire`).  
Era: 1.

### event.disciple_taken

- {date}, {master} took {figure} of {site} as a disciple.
- `why`: {date}, {master} took {figure} of {site} as a disciple. {motive}
- `school`: {date}, {master} took {figure} of {site} into {school}. {motive}

Roles: `figure` (figure); `lost` (maybe figure); `master` (figure); `school` (maybe entity); `site` (site).  
Details: `motive_key` (key: `motive.devotion`, `motive.doubt`, `motive.fear`, `motive.grief`, `motive.knowledge`, `motive.misfortune`, `motive.power`, `motive.shame`, `motive.vision`, `motive.wonder`, `motive.wrong`); `variant` (key: `school`, `why`).  
Era: 1.

### event.dismissed

- {date}, {ruler} stripped {figure} of the office of {position} of {civ}.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Details: `position_key` (key: `position.champion`, `position.high_priest`, `position.marshal`, `position.steward`).  
Era: 1.

### event.divine_wrath

- `blight`: {date}, {god} sent a blight on the fields of {civ}.
- `sickness`: {date}, {god} struck {civ} with a sickness, beginning at {site}.
- `storm`: {date}, {god} sent a great storm over {civ}; {site} lay in ruins of mud and timber.
- `struck_down`: {date}, {god} struck down {figure}, ruler of {civ}, in wrath.

Roles: `civ` (entity); `figure` (maybe figure); `god` (entity); `site` (maybe site).  
Details: `variant` (key: `blight`, `sickness`, `storm`, `struck_down`).  
Era: 1.

### event.duel_fought

- {date}, {figure} beat {loser} in single combat, and {loser} yielded.
- `champions`: {date}, before the armies met, {figure} beat the enemy champion {loser}, who yielded.

Roles: `figure` (figure); `loser` (figure).  
Details: `variant` (maybe key: `champions`).  
Era: 1.

### event.dynasty_founded

- `with_realm`: {date}, {figure} became the first ruler of {civ} and founded {dynasty}.
- `usurped`: {date}, {figure} seized power in {civ} and founded {dynasty}.
- `line_ended`: {date}, the old ruling line of {civ} died out, and {figure} founded {dynasty} to rule in its place.
- `restored`: {date}, {figure} took the throne of {civ}, and {dynasty} ruled again.

Roles: `civ` (entity); `dynasty` (dynasty); `figure` (figure).  
Details: `how_key` (key: `how.line_ended`, `how.restored`, `how.usurped`, `how.with_realm`).  
Era: 0, 1.

### event.embezzled

- {date}, {figure}, {position} of {civ}, began to skim from the treasury.

Roles: `civ` (entity); `figure` (figure).  
Details: `position_key` (key: `position.champion`, `position.high_priest`, `position.marshal`, `position.steward`).  
Era: 1.

### event.embezzlement_discovered

- {date}, {ruler} found that {figure}, {position} of {civ}, had robbed the treasury of {amount} gold.
- `in_time`: {date}, {ruler} caught {figure}, {position} of {civ}, about to rob the treasury.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Details: `amount` (number); `position_key` (key: `position.champion`, `position.high_priest`, `position.marshal`, `position.steward`).  
Era: 1.

### event.executed

- {date}, {civ} put {figure} to death for {cause}.

Roles: `civ` (entity); `figure` (figure).  
Details: `cause_key` (key: `cause.broken_law`, `cause.came_back`, `cause.conquest`, `cause.murder`, `cause.old_blood`, `cause.old_rites`, `cause.strike`, `cause.theft`, `cause.treason`).  
Era: 1.

### event.exiled

- {date}, {figure} was driven out of {civ} and went into exile.

Roles: `civ` (entity); `figure` (figure).  
Era: 1.

### event.faith_prevailed

- {date}, {faith} won the last faithful of {old_faith} in {civ}.

Roles: `civ` (entity); `faith` (entity); `old_faith` (entity).  
Era: 1.

### event.famine

- `farming`: {date}, the harvest of {civ} failed, and famine followed; {deaths} died.
- `herding`: {date}, the herds of {civ} died, and famine followed; {deaths} died.
- `fishing`: {date}, the nets of {civ} came up empty, and famine followed; {deaths} died.
- `hunting`: {date}, the game was gone from the lands of {civ}, and famine followed; {deaths} died.
- `gathering`: {date}, the woods of {civ} bore no fruit, and famine followed; {deaths} died.
- `deep_farming`: {date}, a blight ate the mushroom halls of {civ}, and famine followed; {deaths} died.

Roles: `civ` (entity).  
Details: `deaths` (number); `variant` (key: `deep_farming`, `farming`, `fishing`, `gathering`, `herding`, `hunting`).  
Era: 1.

### event.fate

- `war`: {date}, the hand of fate stirred {civ} against {other}, with a claim to {site}.
- `host`: {date}, fate blessed the host of {civ}. Its neighbours looked on with envy.
- `peace`: {date}, by a turn of fate {civ} and {other} laid their quarrels aside.
- `guide`: {date}, fate showed {figure} the next step on the path of ascension.
- `call`: {date}, {figure} of {site} heard a call no one else could hear, and walked into the wilds.
- `altar`: {date}, the light on the altars of {god} grew dim, and prayers went unanswered.
- `plague`: {date}, an ill wind blew into {civ}.
- `earth`: {date}, fate laid its hand on the ground beneath {site} in {civ}.
- `wild`: {date}, a howl went through the wilds, and every pack and warband answered. The strongest was {band}.
- `rain`: {date}, gentle rains fell on {civ}, and the harvest filled every barn.

Roles: `band` (maybe entity); `civ` (maybe entity); `figure` (maybe figure); `god` (maybe entity); `other` (maybe entity); `site` (maybe site).  
Details: `variant` (key: `altar`, `call`, `earth`, `guide`, `host`, `peace`, `plague`, `rain`, `war`, `wild`).  
Era: 1.

### event.feast

- `last_sheaf`: {date}, {figure} cut the last sheaf of {civ}, ruled the feast for one night, and used it to mock {other} before everyone.
- `first_furrow`: {date}, {figure} and {other} poured the beer on the first field of {civ} together, and became friends.
- `shearing`: {date}, {figure} and {other} wrestled after the shearing in {civ}, and their enmity was over.
- `races`: {date}, {figure} won the great race of {civ} by a head, and {other} never forgave it.
- `first_catch`: {date}, {figure} secretly sold the first catch of {civ}, and {other} told everyone at the feast.
- `boats`: {date}, {figure} and {other} set their lamps on the water side by side in {civ}, and became friends.
- `great_hunt`: {date}, {figure} pulled {other} out from under a wounded boar in the great hunt of {civ}, and they became friends.
- `long_night`: {date}, {figure} said the name of {other} aloud in the longest night of {civ}, and everyone took it for a curse.
- `blossom`: {date}, {figure} shouted at {other} under the blossoming trees of {civ}, and they became enemies.
- `honey`: {date}, {figure} told the bees of {civ} that the quarrel with {other} had died that year, and so it was.
- `lamps`: {date}, {figure} lit the lamp of {other} when all lights were out in {civ}, and their enmity was over.
- `deep_ale`: {date}, {figure} drank the first barrel of ale in {civ} with {other}, the worst enemy of all, and by morning they were friends.

Roles: `civ` (entity); `figure` (figure); `other` (figure).  
Details: `variant` (key: `blossom`, `boats`, `deep_ale`, `first_catch`, `first_furrow`, `great_hunt`, `honey`, `lamps`, `last_sheaf`, `long_night`, `races`, `shearing`).  
Era: 1.

### event.fervour

- {date}, a great fervour for {faith} swept {civ}.

Roles: `civ` (entity); `faith` (entity).  
Era: 1.

### event.figure_born

- {date}, {figure} was born to {parent} and {parent2}.
- `one_parent`: {date}, {figure} was born to {parent}.
- `no_parent`: {date}, {figure} was born.

Roles: `figure` (figure); `parent` (maybe figure); `parent2` (maybe figure).  
Era: 0, 1.

### event.figure_died

- {date}, {figure} died of {cause}.

Roles: `figure` (figure).  
Details: `cause_key` (key: `cause.illness`, `cause.lost_in_wilds`, `cause.old_age`, `cause.pilgrimage`, `cause.plague`).  
Era: 0, 1.

### event.figure_slain

- {date}, {figure} was slain by {slayer} at {site}.

Roles: `figure` (figure); `slayer` (figure).  
Era: 0, 1.

### event.figure_slain_by_band

- {date}, {figure} was slain by {band}.

Roles: `band` (entity); `figure` (figure).  
Era: 1.

### event.first_pair

- {date}, {god} gave life to {first} and {second} in the {biome} of {region}. They were the first of {species}, from whom every people descends.

Roles: `first` (forebear); `god` (entity); `second` (forebear); `species` (species).  
Details: `biome_key` (key: `biome.desert`, `biome.grassland`, `biome.jungle`, `biome.savanna`, `biome.shrubland`, `biome.taiga`, `biome.temperate_forest`, `biome.temperate_rainforest`, `biome.tundra`); `region_id` (number).  
Era: 2.

### event.first_worker

- {date}, {figure} of {site} in {civ} became the first {worker} anyone had heard of. {about}

Roles: `civ` (entity); `figure` (figure); `site` (site).  
Details: `about_key` (key: `occupation.apothecary_about`, `occupation.armourer_about`, `occupation.banker_about`, `occupation.blacksmith_about`, `occupation.castle_builder_about`, `occupation.clockmaker_about`, `occupation.crossbow_maker_about`, `occupation.farmer_about`, `occupation.fisher_about`, `occupation.founder_about`, `occupation.gatherer_about`, `occupation.goldsmith_about`, `occupation.hunter_about`, `occupation.innkeeper_about` and 12 more); `work_key` (key: `occupation.apothecary`, `occupation.armourer`, `occupation.banker`, `occupation.blacksmith`, `occupation.castle_builder`, `occupation.clockmaker`, `occupation.crossbow_maker`, `occupation.farmer`, `occupation.fisher`, `occupation.founder`, `occupation.gatherer`, `occupation.goldsmith`, `occupation.hunter`, `occupation.innkeeper` and 12 more); `worker_key` (key: `worker.apothecary`, `worker.armourer`, `worker.banker`, `worker.blacksmith`, `worker.castle_builder`, `worker.clockmaker`, `worker.crossbow_maker`, `worker.farmer`, `worker.fisher`, `worker.founder`, `worker.gatherer`, `worker.goldsmith`, `worker.hunter`, `worker.innkeeper` and 12 more).  
Era: 1.

### event.fled_to

- {date}, {figure} fled {from} and found refuge in {civ}.
- `exile`: {date}, {figure}, an exile from {from}, found refuge in {civ}.

Roles: `civ` (entity); `figure` (figure); `from` (entity).  
Details: `variant` (maybe key: `exile`).  
Era: 1.

### event.flock_gathered

- `first`: {date}, the first people came to {figure} near {site} with incense and prayers.
- `crowd`: {date}, crowds from all over {civ} prayed to {figure} near {site} as if to a god.

Roles: `civ` (entity); `figure` (figure); `site` (site).  
Details: `variant` (key: `crowd`, `first`).  
Era: 1.

### event.flock_scattered

- {date}, the priests of {faith} drove away the people who prayed to {figure} near {site}.

Roles: `civ` (entity); `faith` (entity); `figure` (figure); `site` (site).  
Era: 1.

### event.food_raid

- {date}, {figure} led the hungry of {civ} against {site} of {victim} and carried off the food; {deaths} died.

Roles: `civ` (entity); `figure` (figure); `site` (site); `victim` (entity).  
Details: `deaths` (number).  
Era: 1.

### event.god_accepted

- {date}, {civ} knelt to {god} as the new god of {domain}, and the temples of {faith} changed their prayers.

Roles: `civ` (entity); `faith` (entity); `god` (entity).  
Details: `domain_key` (key: `domain.death`, `domain.forge`, `domain.harvest`, `domain.healing`, `domain.hearth`, `domain.stars`, `domain.storm`, `domain.war`, `domain.wild`).  
Era: 1.

### event.god_fallen

- `beast`: {date}, {old_god}, cast out of heaven, fell to earth and became {beast}, with a lair at {site}.
- `relic`: {date}, {old_god} perished, and all that was left of the god, {artifact}, fell into {site}.
- `relic_wilds`: {date}, {old_god} perished, and all that was left of the god, {artifact}, fell somewhere in the wilds.
- `faded`: {date}, {old_god}, no longer the god of {domain}, faded until only the name was left.

Roles: `artifact` (maybe artifact); `beast` (maybe figure); `god` (entity); `old_god` (entity); `site` (maybe site).  
Details: `artifact_type_key` (maybe key: `artifact.banner`, `artifact.bow`, `artifact.chalice`, `artifact.circlet`, `artifact.crown`, `artifact.drum`, `artifact.hammer`, `artifact.helm`, `artifact.horn`, `artifact.mask`, `artifact.shield`, `artifact.spear`, `artifact.staff`, `artifact.sword` and 1 more); `creature_key` (maybe key: `creature.giant`, `creature.horror`, `creature.roc`, `creature.serpent`, `creature.wyrm`); `domain_key` (maybe key: `domain.death`, `domain.forge`, `domain.harvest`, `domain.healing`, `domain.hearth`, `domain.stars`, `domain.storm`, `domain.war`, `domain.wild`); `variant` (key: `beast`, `faded`, `relic`, `relic_wilds`).  
Era: 1.

### event.god_remembers

- `vengeance`: {date}, {god} struck down {figure}, who had killed {lost}. The throne of heaven had not made the god forget.
- `old_enemy`: {date}, {god} struck down {figure}, an enemy from the days when the god was mortal.
- `mercy`: {date}, {god} appeared to {figure}, {tie}, and forgave them.
- `forgotten`: {date}, {figure}, {tie}, called on {god} by the old name, and the god did not know the voice.
- `gift`: {date}, {god} came down in the night and blessed {figure}, {tie}.
- `blood_debt`: {date}, {god} struck down {figure}, whose only crime was to be the child of {killer}, the killer of {lost}.
- `too_late`: {date}, {god} came down to avenge {lost}, and found only the grave of {killer}.

Roles: `figure` (maybe figure); `god` (entity); `killer` (maybe figure); `lost` (maybe figure).  
Details: `tie_key` (maybe key: `tie.child`, `tie.disciple`, `tie.forgotten`, `tie.friend`, `tie.master`, `tie.parent`, `tie.rival`, `tie.spouse`); `variant` (key: `blood_debt`, `forgotten`, `gift`, `mercy`, `old_enemy`, `too_late`, `vengeance`).  
Era: 1.

### event.god_welcomed

- {date}, {civ} raised temples to {god}, one of its own and now the god of {domain}, beside the gods of {faith}.

Roles: `civ` (entity); `faith` (entity); `god` (entity).  
Details: `domain_key` (key: `domain.death`, `domain.forge`, `domain.harvest`, `domain.healing`, `domain.hearth`, `domain.stars`, `domain.storm`, `domain.war`, `domain.wild`).  
Era: 1.

### event.grain_given

- {date}, {asker} of {to} asked {civ} for food, and {figure} sent it.
- `oath`: {date}, {asker} of {to} asked {civ} for food. {figure} remembered the oath of {first} and {second}, and sent it.

Roles: `asker` (figure); `civ` (entity); `figure` (figure); `first` (maybe forebear); `second` (maybe forebear); `to` (entity).  
Details: `variant` (maybe key: `oath`).  
Era: 1.

### event.grain_refused

- {date}, {asker} of {to} asked {civ} for food, and {figure} sent the messengers home with nothing.

Roles: `asker` (figure); `civ` (entity); `figure` (figure); `to` (entity).  
Era: 1.

### event.granary_opened

- {date}, {figure} opened the granaries of {civ} to the hungry, and paid for grain until the treasury was nearly bare.

Roles: `civ` (entity); `figure` (figure).  
Era: 1.

### event.granary_shut

- {date}, {figure} shut the granaries of {civ} and kept the food for the court; {deaths} more starved.

Roles: `civ` (entity); `figure` (figure).  
Details: `deaths` (number).  
Era: 1.

### event.guest_slain

- {date}, {slayer} killed {figure} of {from}, who was a guest at {site}. The law of {civ}: {custom}. {why}

Roles: `civ` (entity); `figure` (figure); `from` (entity); `slayer` (figure).  
Details: `custom_key` (key: `custom.law_guest`); `why_key` (key: `why.cruelty`, `why.disgrace`, `why.enemy`, `why.grudge`, `why.scorn`, `why.unknown`).  
Era: 1.

### event.guild_ended

- `crushed`: {date}, {guild} was forbidden, and its money chest was seized.
- `ruined`: {date}, {guild} came to an end with its town.
- `empty`: {date}, {guild} closed its hall, because too few were left.

Roles: `guild` (entity).  
Details: `variant` (key: `crushed`, `empty`, `ruined`).  
Era: 1.

### event.guild_founded

- {date}, {figure} brought the {work} of {site} together and founded {guild}.

Roles: `civ` (entity); `figure` (figure); `guild` (entity); `site` (site).  
Details: `work_key` (key: `occupation.apothecary`, `occupation.armourer`, `occupation.banker`, `occupation.blacksmith`, `occupation.boatwright`, `occupation.bowyer`, `occupation.brewer`, `occupation.bronze_smith`, `occupation.carpenter`, `occupation.castle_builder`, `occupation.clockmaker`, `occupation.crossbow_maker`, `occupation.founder`, `occupation.goldsmith` and 15 more).  
Era: 1.

### event.guild_passed

- `died`: {date}, {figure} became master of {guild} after the death of {old_head}.
- `left`: {date}, {figure} became master of {guild} in the place of {old_head}.

Roles: `figure` (figure); `guild` (entity); `old_head` (figure).  
Details: `variant` (key: `died`, `left`).  
Era: 1.

### event.guild_strike

- `yielded`: {date}, {figure} led {guild} in a strike against the new taxes. No work was done in {site} until {ruler} gave half of the money back.
- `crushed`: {date}, {figure} led {guild} in a strike against the new taxes. {ruler} answered with soldiers.

Roles: `civ` (entity); `figure` (figure); `guild` (entity); `ruler` (figure); `site` (site).  
Details: `variant` (key: `crushed`, `yielded`); `work_key` (key: `occupation.armourer`, `occupation.blacksmith`, `occupation.boatwright`, `occupation.brewer`, `occupation.bronze_smith`, `occupation.carpenter`, `occupation.castle_builder`, `occupation.goldsmith`, `occupation.mason`, `occupation.miller`, `occupation.miner`, `occupation.moneyer`, `occupation.potter`, `occupation.salter` and 4 more).  
Era: 1.

### event.heaven_challenged

- {date}, above {site}, {figure} climbed to heaven and challenged {god}, the god of {domain}.

Roles: `figure` (figure); `god` (entity); `site` (site).  
Details: `domain_key` (key: `domain.death`, `domain.forge`, `domain.harvest`, `domain.healing`, `domain.hearth`, `domain.stars`, `domain.storm`, `domain.war`, `domain.wild`).  
Era: 1.

### event.hermit_found

- {date}, travellers near {site} came upon {figure}, a hermit {age} years old who had long since reached the stage of {stage} by {way}.

Roles: `figure` (figure); `site` (site).  
Details: `age` (number); `stage_key` (key: `stage.core`, `stage.foundation`, `stage.soul`); `way_key` (key: `way.blood`, `way.incense`, `way.stillness`, `way.sword`).  
Era: 1.

### event.hero_deed

- `farming`: {date}, {hero}, the first hero among {species}, climbed into the garden of {god} and came back with a fistful of stolen seed. Before that, nobody had sown a field.
- `herding`: {date}, {hero}, the first hero among {species}, followed a wild herd through the {biome} of {region} for a whole winter, until the animals followed {hero} home.
- `fishing`: {date}, {hero}, the first hero among {species}, hollowed out a fallen tree and rowed beyond the sight of land. Everyone was in mourning when {hero} came back with a full net.
- `hunting`: {date}, {hero}, the first hero among {species}, lived one winter with the wolves in the {biome} of {region}, and taught the others to hunt as they do.
- `gathering`: {date}, {hero}, the first hero among {species}, tasted every fruit and root in the {biome} of {region}, nearly died three times, and so the others learned what could be eaten.
- `deep_farming`: {date}, {hero}, the first hero among {species}, walked into the dark under {region} without a lamp, and came back with food that grows where no sun shines.
- `fire`: {date}, {hero}, the first hero among {species}, asked {god} for fire, was refused, and took it.

Roles: `god` (entity); `hero` (forebear); `species` (species).  
Details: `biome_key` (key: `biome.grassland`, `biome.jungle`, `biome.mountain`, `biome.savanna`, `biome.shrubland`, `biome.taiga`, `biome.temperate_forest`, `biome.temperate_rainforest`, `biome.tundra`); `region_id` (number); `variant` (key: `deep_farming`, `farming`, `fishing`, `gathering`, `herding`, `hunting`).  
Era: 2.

### event.hunger_oath

- {date}, {figure} of {site} buried {child}, who had starved, and swore to bring down {ruler}.

Roles: `child` (figure); `civ` (entity); `figure` (figure); `ruler` (figure).  
Era: 1.

### event.law_broken

- `granary`: {date}, {figure} stole from the common granary at {site}, and {victim} saw it. The law of {civ}: {custom}. {why}
- `boundary`: {date}, {figure} moved a boundary stone near {site} and took a strip of the land of {victim}. The law of {civ}: {custom}. {why}
- `stolen_herd`: {date}, {figure} drove off the herd of {victim} by night near {site}. The law of {civ}: {custom}. {why}
- `castaway`: {date}, {figure} saw {victim} in the water near {site} and rowed on; others pulled them out. The law of {civ}: {custom}. {why}
- `wreck`: {date}, {figure} took from {victim} what the water had washed ashore near {site}. The law of {civ}: {custom}. {why}
- `share`: {date}, {figure} ate the kill alone near {site} while {victim} went hungry. The law of {civ}: {custom}. {why}
- `trespass`: {date}, {figure} hunted on the ground of {victim} near {site} without asking. The law of {civ}: {custom}. {why}
- `axe`: {date}, {figure} felled a fruit tree that belonged to {victim} near {site}. The law of {civ}: {custom}. {why}
- `third_fruit`: {date}, {figure} stripped the trees near {site} bare, though {victim} had warned against it. The law of {civ}: {custom}. {why}
- `sealed_store`: {date}, {figure} opened the sealed stores at {site} with a false key, and {victim} found the seal broken. The law of {civ}: {custom}. {why}
- `debt`: {date}, {figure} refused at {site} to pay {victim} the debt of a dead parent. The law of {civ}: {custom}. {why}

Roles: `civ` (entity); `figure` (figure); `grave` (maybe figure); `victim` (figure).  
Details: `custom_key` (key: `custom.law_axe`, `custom.law_boundary`, `custom.law_castaway`, `custom.law_debt`, `custom.law_granary`, `custom.law_sealed_store`, `custom.law_share`, `custom.law_stolen_herd`, `custom.law_third_fruit`, `custom.law_trespass`, `custom.law_wreck`); `variant` (key: `axe`, `boundary`, `castaway`, `debt`, `granary`, `sealed_store`, `share`, `stolen_herd`, `third_fruit`, `trespass`, `wreck`); `why_key` (key: `why.cruelty`, `why.disgrace`, `why.empty_treasury`, `why.enemy`, `why.grave`, `why.greed`, `why.hunger`, `why.scorn`, `why.starved_child`, `why.unknown`).  
Era: 1.

### event.law_enforced

- `hand`: {date}, {ruler} held to the law, and {figure} lost a hand.
- `labour`: {date}, {ruler} held to the law, and {figure} did a year of labour before the eyes of all.
- `last_hand`: {date}, {ruler} held to the law, and {figure} lost the hand that was left.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Details: `variant` (key: `hand`, `labour`, `last_hand`).  
Era: 1.

### event.law_pardoned

- `wronged`: {date}, {ruler} let {figure} go unpunished, and {victim} left the court without a word.
- `slain`: {date}, {ruler} let {figure} go unpunished for the death of {victim}.
- `forgiven`: {date}, {ruler} was the one who had been wronged, and let {figure} go unpunished.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure); `victim` (figure).  
Details: `variant` (key: `forgiven`, `slain`, `wronged`).  
Era: 1.

### event.livelihood_changed

- {date}, the people of {site} gave up {old} and turned to {new}.

Roles: `civ` (entity); `site` (site).  
Details: `new_key` (key: `livelihood.deep_farming`, `livelihood.farming`, `livelihood.fishing`, `livelihood.gathering`, `livelihood.herding`, `livelihood.hunting`); `old_key` (key: `livelihood.deep_farming`, `livelihood.farming`, `livelihood.fishing`, `livelihood.gathering`, `livelihood.herding`, `livelihood.hunting`).  
Era: 1.

### event.livelihood_quarrel

- `fields`: {date}, the herds of {civ} trampled the fields of {victim} near {site}.
- `woods`: {date}, farmers of {civ} cleared the hunting woods of {victim} near {site}.
- `groves`: {date}, farmers of {civ} burned groves of {victim} near {site} to make fields.
- `pasture`: {date}, farmers of {civ} ploughed up the pasture of {victim} near {site}.
- `waters`: {date}, boats of {civ} cut the nets of {victim} near {site}.

Roles: `civ` (entity); `site` (site); `victim` (entity).  
Details: `variant` (key: `fields`, `groves`, `pasture`, `waters`, `woods`).  
Era: 1.

### event.mad_cultivator_slain

- {date}, {slayer} of {civ} brought down the mad {figure} at {site}.

Roles: `civ` (entity); `figure` (figure); `slayer` (figure).  
Era: 1.

### event.married

- {date}, {figure} married {spouse}.

Roles: `figure` (figure); `spouse` (figure).  
Era: 0, 1.

### event.martyred

- {date}, {ruler} of {civ} had {figure} put to death for preaching a foreign faith.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Era: 1.

### event.miracle

- `plague_stayed`: {date}, {god} heard the prayers of {civ} and stayed the plague at {site}; half the dying rose from their beds.
- `famine_ended`: {date}, {god} answered the hungry of {civ}: the granaries of {site} filled overnight.
- `battle_turned`: {date}, at {site}, {god} came down on the side of {civ} and broke the enemy line.
- `spring`: {date}, {god} opened a spring of healing water at {site} in {civ}; pilgrims came from far away.
- `ruler_healed`: {date}, {figure} of {civ} lay dying, and {god} raised them up whole.
- `disaster_spared`: {date}, {god} turned {disaster} away from {site} in {civ}.

Roles: `civ` (entity); `figure` (maybe figure); `god` (entity); `site` (site).  
Details: `disaster_key` (maybe key: `disaster.drought`, `disaster.earthquake`, `disaster.eruption`, `disaster.flood`, `disaster.storm`, `disaster.wildfire`); `variant` (key: `battle_turned`, `disaster_spared`, `famine_ended`, `plague_stayed`, `ruler_healed`, `spring`).  
Era: 1.

### event.murder_discovered

- {date}, {civ} found out that {figure} had murdered {victim}.

Roles: `civ` (entity); `figure` (figure); `victim` (figure).  
Era: 1.

### event.murder_failed

- {date}, {figure} tried to murder {target} and failed.

Roles: `figure` (figure); `target` (figure).  
Era: 1.

### event.murdered

- {date}, {murderer} murdered {figure} at {site}.

Roles: `figure` (figure); `murderer` (figure).  
Era: 1.

### event.name_cleared

- `home`: {date}, {civ} learned that {figure} had been innocent, and opened the gate. Nobody found the right words.
- `away`: {date}, {civ} learned that {figure} had been innocent, and sent a messenger. By then {figure} had another home.

Roles: `civ` (entity); `figure` (figure).  
Details: `variant` (key: `away`, `home`).  
Era: 1.

### event.new_age

- {date}, {civ} entered the {age}.

Roles: `civ` (entity).  
Details: `age_key` (key: `age.invention`, `age.iron`, `age.steel`).  
Era: 1.

### event.new_god

- {date}, the prophets of {faith} proclaimed a new god, {god}, the god of {domain}.

Roles: `faith` (entity); `god` (entity).  
Details: `domain_key` (key: `domain.death`, `domain.forge`, `domain.harvest`, `domain.healing`, `domain.hearth`, `domain.stars`, `domain.storm`, `domain.war`, `domain.wild`).  
Era: 1.

### event.oath_betrayed

- `grain`: {date}, hunger came to {other_species}, and {hero} went to {traitor} for the food that had been sworn. {traitor} barred the gate and listened to the knocking until it stopped.
- `peace`: {date}, {traitor} dug up the weapons under the stone at night, and came with armed {species} to the feast where {hero} was sleeping.
- `craft`: {date}, when {traitor} had learned everything {hero} knew, {traitor} cut the rope on the mountain and went home alone.

Roles: `hero` (forebear); `other_species` (species); `species` (species); `traitor` (forebear).  
Details: `variant` (key: `craft`, `grain`, `peace`).  
Era: 2.

### event.oath_broken

- `war`: {date}, {figure} sent the army of {civ} against {to}. The oath of {first} and {second} was broken.
- `grain`: {date}, {figure} of {civ} let {to} go hungry. The oath of {first} and {second} was broken.
- `stone`: {date}, {to} waited at the stone for {figure} of {civ}, who did not come. The oath of {first} and {second} was broken.

Roles: `civ` (entity); `figure` (figure); `first` (forebear); `second` (forebear); `to` (entity).  
Details: `variant` (key: `grain`, `stone`, `war`).  
Era: 1.

### event.oath_kept

- `alone`: {date}, everything spoke for a war of {civ} against {to}. {figure} remembered the oath of {first} and {second}, and sent the army home.
- `marshal`: {date}, {other} had the army of {civ} ready to march on {to}. {figure} remembered the oath of {first} and {second}, and sent it home. {other} called it cowardice.
- `stone`: {date}, {figure} of {civ} went to the stone as those before had done, and swore the oath of {first} and {second} to {other} of {to}.

Roles: `civ` (entity); `figure` (figure); `first` (forebear); `other` (maybe figure); `second` (forebear); `to` (entity).  
Details: `variant` (key: `alone`, `marshal`, `stone`).  
Era: 1.

### event.oath_of_vengeance

- {date}, {figure} swore to avenge {slain} on {enemy}.

Roles: `enemy` (entity); `figure` (figure); `slain` (figure).  
Era: 1.

### event.oath_renewed

- `together`: {date}, {figure} went unarmed to {other} of {to}, knelt at the stone of {hero}, and the two of them swore the old oath again. The curse on {dynasty} was lifted.
- `grave`: {date}, {figure} went alone to the stone of {hero}, whose people no longer had a ruler to ask, and swore the old oath again. The curse on {dynasty} was lifted.
- `ruins`: {date}, {figure} went unarmed to {other} of {to}, set up the broken stone of {hero} again, and the two of them swore the old oath beside it. The curse on {dynasty} was lifted.

Roles: `civ` (entity); `dynasty` (dynasty); `figure` (figure); `hero` (forebear); `other` (maybe figure); `to` (maybe entity).  
Details: `variant` (key: `grave`, `ruins`, `together`).  
Era: 1.

### event.oath_spurned

- {date}, {figure} came to {to} to swear the old oath again and lift the curse on {dynasty}. {other} answered that {hero} was still dead.

Roles: `civ` (entity); `dynasty` (dynasty); `figure` (figure); `hero` (forebear); `other` (figure); `to` (entity).  
Era: 1.

### event.old_oath

- `grain`: {date}, {first} and {second} shared the last bread of a bad winter and swore that neither of their peoples, {species} and {other_species}, would ever let the other starve.
- `peace`: {date}, {first} and {second} fought for a day and a night, and neither could win. They buried their weapons under one stone and swore peace between {species} and {other_species}.
- `craft`: {date}, {first} and {second} taught each other all they knew, and swore that {species} and {other_species} would keep no secret from each other.

Roles: `first` (forebear); `other_species` (species); `second` (forebear); `species` (species).  
Details: `variant` (key: `craft`, `grain`, `peace`).  
Era: 2.

### event.old_rite

- {date}, {civ} would not kneel to {god} in the place of {old_god}, and broke from {old_faith} to found {faith}.

Roles: `civ` (entity); `faith` (entity); `god` (entity); `old_faith` (entity); `old_god` (entity).  
Era: 1.

### event.path_taken

- {date}, {figure} left {site} for the wilds to walk the path of ascension.
- `why`: {date}, {figure} left {site} for the wilds, to become a god by {way}. {motive}

Roles: `figure` (figure); `lost` (maybe figure); `site` (site).  
Details: `motive_key` (key: `motive.book`, `motive.devotion`, `motive.doubt`, `motive.fear`, `motive.grief`, `motive.knowledge`, `motive.misfortune`, `motive.power`, `motive.shame`, `motive.vision`, `motive.wonder`, `motive.wrong`); `variant` (key: `why`); `way_key` (key: `way.blood`, `way.incense`, `way.stillness`, `way.sword`).  
Era: 1.

### event.peace_treaty

- {date}, {party_a} and {party_b} made peace, ending {war}: {outcome}.

Roles: `party_a` (entity); `party_b` (entity).  
Details: `outcome_key` (key: `outcome.attacker_won`, `outcome.defender_won`, `outcome.stalemate`).  
Era: 0, 1.

### event.pilgrimage

- {date}, {figure} made a pilgrimage to {site}, holy to {faith}.

Roles: `faith` (entity); `figure` (figure); `site` (site).  
Era: 1.

### event.plague

- {date}, a plague broke out in {site} and spread through {civ}; {deaths} died.
- `named`: {date}, a sickness they named the {plague_adj} {plague_noun} broke out in {site} and spread through {civ}; {deaths} died.
- `spread`: {date}, the {plague_adj} {plague_noun} came from {from} to {civ}, first at {site}; {deaths} died.

Roles: `civ` (entity); `from` (maybe entity); `site` (site).  
Details: `deaths` (number); `plague_adj_key` (maybe key: `plague.black`, `plague.burning`, `plague.grey`, `plague.red`, `plague.sleeping`, `plague.weeping`); `plague_noun_key` (maybe key: `plague.cough`, `plague.fever`, `plague.pox`, `plague.rot`, `plague.sweat`); `variant` (maybe key: `named`, `spread`).  
Era: 0, 1.

### event.plot_discovered

- {date}, {ruler} uncovered the plot of {figure} in {civ}.
- `lured`: {date}, {ruler} learned what {figure} was planning in exile, sent a false promise of peace, and had {figure} seized at the border of {civ}.
- `betrayed`: {date}, a companion in exile sold the plot of {figure} to {ruler}, and riders brought {figure} back to {civ} in chains.
- `returned`: {date}, {figure} came back to {civ} in secret to raise a revolt, and was recognised at {site} by the people of {ruler}.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Details: `variant` (maybe key: `betrayed`, `lured`, `returned`).  
Era: 1.

### event.plot_formed

- {date}, {figure} began to plot against {target}, {position} of {civ}.

Roles: `civ` (entity); `figure` (figure); `target` (figure).  
Details: `position_key` (key: `position.hold_lord`, `position.monarch`, `position.warchief`, `position.warden`).  
Era: 1.

### event.preached

- {date}, {figure} preached {faith} in {civ}.

Roles: `civ` (entity); `faith` (entity); `figure` (figure).  
Era: 1.

### event.proof_sought

- `found`: {date}, {figure} searched the rooms of {old} for the knife, found it, and threw it where nobody would look.
- `missed`: {date}, {figure} searched the rooms of {old} for the knife until it grew light, and did not find it.

Roles: `figure` (figure); `old` (figure).  
Details: `variant` (key: `found`, `missed`).  
Era: 1.

### event.purge_repelled

- {date}, the soldiers of {civ} came for {school}, and {figure} sent them home beaten.

Roles: `civ` (entity); `figure` (figure); `school` (entity).  
Era: 1.

### event.quarrel

- {date}, {figure} and {other} quarrelled at the court of {civ} and became enemies.

Roles: `civ` (entity); `figure` (figure); `other` (figure).  
Era: 1.

### event.quest_begun

- {date}, {figure} set out from {site} to {quest}.

Roles: `artifact` (maybe artifact); `beast` (maybe figure); `figure` (figure); `site` (site).  
Details: `quest_key` (key: `quest.find_relic`, `quest.reclaim_relic`, `quest.slay_beast`).  
Era: 1.

### event.quest_failed

- {date}, {figure} came home without success from the quest to {quest}.

Roles: `artifact` (artifact); `figure` (figure).  
Details: `quest_key` (key: `quest.find_relic`, `quest.reclaim_relic`).  
Era: 1.

### event.raid

- {date}, raiders from {attacker} plundered {site} of {defender}; {deaths} died.

Roles: `attacker` (entity); `defender` (entity); `site` (site).  
Details: `deaths` (number).  
Era: 0, 1.

### event.rebel_defeat

- {date}, the army of {civ} beat the rebels of {figure} at {site}, and {casualties} fell.

Roles: `civ` (entity); `figure` (figure); `site` (site).  
Details: `casualties` (number).  
Era: 1.

### event.rebel_victory

- {date}, the rebels of {figure} beat the army of {civ} at {site}, and {casualties} fell.

Roles: `civ` (entity); `figure` (figure); `site` (site).  
Details: `casualties` (number).  
Era: 1.

### event.rebellion

- {date}, {figure} rose in rebellion against {ruler} in {civ}, beginning {war}.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Era: 1.

### event.rebellion_crushed

- {date}, the rebellion of {figure} against {civ} came to an end.

Roles: `civ` (entity); `figure` (figure).  
Era: 1.

### event.refugees_arrived

- {date}, {refugees} people fled from {from_site} to {site}.

Roles: `from_site` (site); `site` (site).  
Details: `refugees` (number).  
Era: 1.

### event.regency_ended

- {date}, {ruler} was grown. {figure} gave back the seal of {civ} and stepped down from beside the throne.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Era: 1.

### event.regency_kept

- {date}, {ruler} was grown and asked for the seal of {civ}. {figure} said that it was too early, and kept it.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Era: 1.

### event.regent_named

- `parent`: {date}, {ruler} sat on the throne of {civ} at the age of {age}. {figure}, who had raised the child, ruled as regent.
- `kin`: {date}, {ruler} sat on the throne of {civ} at the age of {age}. {figure}, of the same house, ruled as regent.
- `court`: {date}, {ruler} sat on the throne of {civ} at the age of {age}. No one of the house could rule for a child, so {figure} of the court did.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Details: `age` (number); `variant` (key: `court`, `kin`, `parent`).  
Era: 1.

### event.regent_ousted

- {date}, {ruler} walked into the council of {civ} with armed friends, and took the seal out of the hand of {figure}.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Era: 1.

### event.religion_founded

- {date}, the prophet {figure} began to preach {faith}.

Roles: `faith` (entity); `figure` (figure).  
Era: 0.

### event.rite_banned

- {date}, {figure} forbade the people of {site} to bury their dead in the way of {old_civ}, where {custom}.

Roles: `civ` (entity); `figure` (figure); `old_civ` (entity); `site` (site).  
Details: `custom_key` (key: `custom.burial_boat`, `custom.burial_field`, `custom.burial_forest`, `custom.burial_horse`, `custom.burial_leaves`, `custom.burial_mound`, `custom.burial_seed`, `custom.burial_sky`, `custom.burial_spores`, `custom.burial_stone`, `custom.burial_tide`, `custom.burial_tree`).  
Era: 1.

### event.rite_defied

- {date}, {figure} of {site} buried the dead by night in the way of {old_civ}, where {custom}, and did not deny it when {ruler} asked.

Roles: `civ` (entity); `figure` (figure); `old_civ` (entity); `ruler` (figure); `site` (site).  
Details: `custom_key` (key: `custom.burial_boat`, `custom.burial_field`, `custom.burial_forest`, `custom.burial_horse`, `custom.burial_leaves`, `custom.burial_mound`, `custom.burial_seed`, `custom.burial_sky`, `custom.burial_spores`, `custom.burial_stone`, `custom.burial_tide`, `custom.burial_tree`).  
Era: 1.

### event.saint_venerated

- {date}, {faith} venerated {figure} as a saint, and the tomb at {site} became a holy place.

Roles: `faith` (entity); `figure` (figure); `site` (site).  
Era: 1.

### event.schism

- {date}, {figure} broke away from {old_faith} and founded {faith}, which {civ} adopted.

Roles: `civ` (entity); `faith` (entity); `figure` (figure); `old_faith` (entity).  
Era: 0, 1.

### event.school_banned

- {date}, {civ} outlawed {school}.

Roles: `civ` (entity); `school` (entity).  
Era: 1.

### event.school_clash

- {date}, {figure} of {school} fought {loser} of {other}, and won.

Roles: `figure` (figure); `loser` (figure); `other` (entity); `school` (entity).  
Era: 1.

### event.school_ended

- `empty`: {date}, nobody was left to teach at {school} after {figure}, and its doors stayed shut.
- `purged`: {date}, the soldiers of {civ} burned {school} to the ground, and its disciples scattered.

Roles: `civ` (maybe entity); `figure` (maybe figure); `school` (entity).  
Details: `variant` (key: `empty`, `purged`).  
Era: 1.

### event.school_feud

- {date}, {school} and {other} became enemies {reason}.

Roles: `other` (entity); `school` (entity).  
Details: `reason_key` (key: `feud.blood`, `feud.disciples`, `feud.killing`).  
Era: 1.

### event.school_founded

- {date}, {figure} founded {school} near {site} to teach {way}, with {disciple} as the first disciple.

Roles: `canon` (maybe entity); `disciple` (figure); `figure` (figure); `school` (entity); `site` (site).  
Details: `way_key` (key: `way.blood`, `way.incense`, `way.stillness`, `way.sword`).  
Era: 1.

### event.school_passed

- `died`: {date}, {old_head} was gone, and {figure} became the head of {school}.
- `ascended`: {date}, {figure} became the head of {school}, whose last head, {old_head}, now sat on a throne in heaven.
- `mad`: {date}, {figure} took the place of the mad {old_head} at the head of {school}.

Roles: `figure` (figure); `old_head` (figure); `school` (entity).  
Details: `variant` (key: `ascended`, `died`, `mad`).  
Era: 1.

### event.school_split

- {date}, {figure} would not bow to {rival}, left {old_school} and founded {school}.
- `heresy`: {date}, {rival} called {canon} a heresy, and {figure} left {old_school} and founded {school} to teach it.

Roles: `canon` (maybe entity); `figure` (figure); `old_school` (entity); `rival` (figure); `school` (entity).  
Details: `variant` (maybe key: `heresy`); `way_key` (key: `way.blood`, `way.incense`, `way.stillness`, `way.sword`).  
Era: 1.

### event.secret_kept

- `kin`: {date}, {figure} asked {other} nothing and told nobody. It was family.
- `friend`: {date}, {figure} swore to {other} never to speak of it, and from then on carried half of it.
- `afraid`: {date}, {figure} knew what {other} was able to do, and said nothing.

Roles: `figure` (figure); `other` (figure).  
Details: `variant` (key: `afraid`, `friend`, `kin`).  
Era: 1.

### event.secret_learned

- `murder`: {date}, {figure} found the knife that had killed {victim}, and knew whose it was. It belonged to {other}.
- `murder_close`: {date}, {other} talked in their sleep, and {figure} learned how {victim} had died.
- `theft`: {date}, {figure} counted the treasury of {victim} twice, and both times the trail led to {other}.
- `theft_close`: {date}, {figure} found more gold under the floor of {other} than anyone in office is ever paid.
- `lie`: {date}, {figure} met the witness whom {other} had paid to speak against {victim}.
- `lie_close`: {date}, {other} had drunk too much, and boasted to {figure} of the lie that had brought down {victim}.
- `lie_own`: {date}, a stranger asked {figure} for forgiveness, and told of the money that {other} had paid for a false word.
- `murder_again`: {date}, {figure} went through what {old} had left behind, and found the knife that had killed {victim}. Now {figure} knew what {old} had known: it belonged to {other}.
- `murder_papers`: {date}, among the papers of {old}, {figure} found a page that told how {victim} had died, and that it was the work of {other}.
- `theft_papers`: {date}, among the papers of {old}, {figure} found a list of all that {other} had taken from {victim}.
- `lie_papers`: {date}, among the papers of {old}, {figure} found the name of the witness whom {other} had paid to speak against {victim}.

Roles: `figure` (figure); `old` (maybe figure); `other` (figure); `victim` (entity or figure).  
Details: `variant` (key: `lie`, `lie_close`, `lie_own`, `lie_papers`, `murder`, `murder_again`, `murder_close`, `murder_papers`, `theft`, `theft_close`, `theft_papers`).  
Era: 1.

### event.secret_passed

- `deathbed`: {date}, {figure} was the only one who had heard the last words of {old}, and they were all about {other}.
- `letter`: {date}, {figure} opened a letter that {old} had left, to be read only in case of a violent death. It was about {other}.

Roles: `figure` (figure); `old` (figure); `other` (figure).  
Details: `variant` (key: `deathbed`, `letter`).  
Era: 1.

### event.secret_told

- `murder`: {date}, {figure} stood up before all of {civ} and said that {target} had murdered {victim}.
- `murder_late`: {date}, {figure} could not carry it any longer, and told {civ} that {target} had murdered {victim}.
- `theft`: {date}, {figure} laid the true books of the treasury before the court of {civ}, and every page spoke against {target}.
- `theft_late`: {date}, {figure} could not carry it any longer, and told {civ} where its gold had gone: to {target}.
- `lie`: {date}, {figure} brought the paid witness before the court of {civ}, and everyone heard how {target} had lied about {victim}.
- `lie_late`: {date}, {figure} could not carry it any longer, and told {civ} that {victim} had been brought down by a lie of {target}.
- `lie_own`: {date}, {figure} brought the paid witness before the court of {civ}, and everyone heard who had been lying all those years: {target}.
- `murder_sorry`: {date}, {figure} said before all of {civ} what should have been said long before: {target} had murdered {victim}.
- `theft_sorry`: {date}, {figure} said before all of {civ} what should have been said long before: {target} had robbed the treasury.
- `lie_sorry`: {date}, {figure} said before all of {civ} what should have been said long before: {target} had lied about {victim}.

Roles: `civ` (entity); `figure` (figure); `target` (figure); `victim` (entity or figure).  
Details: `variant` (key: `lie`, `lie_late`, `lie_own`, `lie_sorry`, `murder`, `murder_late`, `murder_sorry`, `theft`, `theft_late`, `theft_sorry`).  
Era: 1.

### event.seized_throne

- {date}, {figure} took the seat of {position} of {civ} by force.

Roles: `civ` (entity); `figure` (figure).  
Details: `position_key` (key: `position.hold_lord`, `position.monarch`, `position.warchief`, `position.warden`).  
Era: 1.

### event.silence_weighed

- `death`: {date}, {figure} stood at the grave of {victim}, and knew that one word about {other}, spoken in time, would have been enough.
- `blame`: {date}, {figure} watched {victim} being led to the gate for what {other} had done, and did not say a word.
- `exile`: {date}, {figure} thought of {victim}, cast out for what {other} had done, and could not sleep.
- `lie`: {date}, {figure} met {victim}, who had lost an office to the lie of {other}, and could not look them in the eye.

Roles: `figure` (figure); `other` (figure); `victim` (figure).  
Details: `variant` (key: `blame`, `death`, `exile`, `lie`).  
Era: 1.

### event.site_abandoned

- {date}, {site} was abandoned after {cause}.

Roles: `site` (site).  
Details: `cause_key` (key: `cause.decline`, `cause.plague`, `cause.realm_fell`).  
Era: 0, 1.

### event.site_captured

- {date}, {civ} took {site} from {loser}.

Roles: `civ` (entity); `loser` (entity); `site` (site).  
Era: 0, 1.

### event.site_ceded

- {date}, under the peace {loser} gave {site} to {civ}.

Roles: `civ` (entity); `loser` (entity); `site` (site).  
Era: 1.

### event.site_destroyed

- {date}, {site} in {civ} was left in ruins by {cause}; its last people fled.

Roles: `civ` (entity); `site` (site).  
Details: `cause_key` (key: `cause.earthquake`, `cause.eruption`, `cause.wildfire`).  
Era: 1.

### event.site_destroyed_by_beast

- {date}, {beast} laid waste to {site}.

Roles: `beast` (figure); `site` (site).  
Era: 0, 1.

### event.site_founded

- {date}, {civ} founded {site}.

Roles: `civ` (entity); `site` (site).  
Era: 0.

### event.site_grew

- {date}, {site} grew from a {old_type} into a {new_type}.

Roles: `site` (site).  
Details: `new_type_key` (key: `site.city`, `site.town`, `site.village`); `old_type_key` (key: `site.hamlet`, `site.town`, `site.village`).  
Era: 1.

### event.site_resettled

- {date}, settlers from {civ} moved into the ruins of {site}.

Roles: `civ` (entity); `site` (site).  
Era: 0, 1.

### event.site_sacked

- {date}, {attacker} sacked {site} and left it in ruins.

Roles: `attacker` (entity); `site` (site).  
Era: 0, 1.

### event.slain_by_blood_cultivator

- {date}, {figure} of {civ} hunted {slayer} to {site}, and was slain there.

Roles: `civ` (entity); `figure` (figure); `slayer` (figure).  
Era: 1.

### event.slain_by_mad_cultivator

- {date}, {figure} of {civ} tried to stop the mad {slayer} at {site} and was slain.

Roles: `civ` (entity); `figure` (figure); `slayer` (figure).  
Era: 1.

### event.slain_in_duel

- {date}, {slayer} killed {figure} in single combat at {site}.
- `champions`: {date}, before the armies met, {slayer} killed the enemy champion {figure} in single combat.

Roles: `figure` (figure); `slayer` (figure).  
Details: `variant` (maybe key: `champions`).  
Era: 1.

### event.slain_in_feud

- {date}, {slayer} of {school} killed {figure} of {other}.

Roles: `figure` (figure); `other` (entity); `school` (entity); `slayer` (figure).  
Era: 1.

### event.slain_in_purge

- {date}, {figure} died at the gate of {school}, facing the soldiers of {civ}.

Roles: `civ` (entity); `figure` (figure); `school` (entity).  
Era: 1.

### event.slander_exposed

- {date}, {figure} slandered {target} before {ruler} of {civ}, and the lie came out.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure); `target` (figure).  
Era: 1.

### event.slandered

- {date}, {figure} poisoned the ear of {ruler} against {target}, {position} of {civ}.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure); `target` (figure).  
Details: `position_key` (key: `position.champion`, `position.high_priest`, `position.marshal`, `position.steward`).  
Era: 1.

### event.species_faded

- {date}, the last of {species} were gone. {cause}

Roles: `species` (species).  
Details: `cause_key` (key: `fade.cold`, `fade.descendants`, `fade.forsaken`, `fade.hunger`, `fade.kin`).  
Era: 2.

### event.species_shaped

- `home`: {date}, {god}, the god of {domain}, wanted {wish}, and changed those of {parent} who had stayed in the {biome} of {region}. {change} They became {species}.
- `land`: {date}, {god}, the god of {domain}, wanted {wish}, and led some of {parent} to the {biome} of {region}. {change} They became {species}.
- `sea`: {date}, {god}, the god of {domain}, wanted {wish}, and led some of {parent} across the sea to the {biome} of {region}. {change} They became {species}.

Roles: `god` (entity); `parent` (species); `species` (species).  
Details: `biome_key` (key: `biome.desert`, `biome.glacier`, `biome.grassland`, `biome.jungle`, `biome.mountain`, `biome.savanna`, `biome.shrubland`, `biome.swamp`, `biome.taiga`, `biome.temperate_forest`, `biome.temperate_rainforest`, `biome.tundra`); `change_key` (key: `change.biome.desert`, `change.biome.glacier`, `change.biome.grassland`, `change.biome.jungle`, `change.biome.mountain`, `change.biome.savanna`, `change.biome.shrubland`, `change.biome.swamp`, `change.biome.taiga`, `change.biome.temperate_forest`, `change.biome.temperate_rainforest`, `change.biome.tundra`, `change.race.dwarf`, `change.race.elf` and 2 more); `domain_key` (key: `domain.death`, `domain.forge`, `domain.harvest`, `domain.healing`, `domain.hearth`, `domain.stars`, `domain.storm`, `domain.war`, `domain.wild`); `region_id` (number); `variant` (key: `home`, `land`, `sea`); `wish_key` (key: `wish.domain.death`, `wish.domain.forge`, `wish.domain.harvest`, `wish.domain.healing`, `wish.domain.hearth`, `wish.domain.stars`, `wish.domain.storm`, `wish.domain.war`, `wish.domain.wild`).  
Era: 2.

### event.starved

- {date}, {figure}, a child, starved at {site}.

Roles: `civ` (entity); `figure` (figure).  
Era: 1.

### event.struck_from_heaven

- {date}, {god} struck {figure} from heaven, and a burning star fell near {site}.

Roles: `figure` (figure); `god` (entity).  
Era: 1.

### event.succeeded

- {date}, {figure} succeeded {predecessor} as {position} of {civ}.

Roles: `civ` (entity); `figure` (figure); `predecessor` (figure).  
Details: `position_key` (key: `position.hold_lord`, `position.monarch`, `position.warchief`, `position.warden`).  
Era: 1.

### event.succession_disputed

- {date}, {rival} disputed the right of {figure} to rule {civ}, but {figure} took the throne.

Roles: `civ` (entity); `figure` (figure); `rival` (figure).  
Era: 0, 1.

### event.taxes_raised

- {date}, {ruler} of {civ} squeezed the towns with heavy new taxes.
- `no_ruler`: {date}, {civ} squeezed the towns with heavy new taxes.

Roles: `civ` (entity); `ruler` (figure).  
Era: 1.

### event.tech_discovered

- {date}, {figure} of {civ} mastered {tech}, building on the skill of the {work}.
- `no_sage`: {date}, the {work} of {civ} found out the secret of {tech} by themselves.

Roles: `civ` (entity); `figure` (maybe figure).  
Details: `tech_key` (key: `tech.academies`, `tech.astronomy`, `tech.banking`, `tech.blast_furnace`, `tech.bronze_casting`, `tech.canals`, `tech.castles`, `tech.clockwork`, `tech.coinage`, `tech.compass`, `tech.crop_rotation`, `tech.crossbow`, `tech.deep_shafts`, `tech.fine_glass` and 12 more); `variant` (maybe key: `no_sage`); `work_key` (maybe key: `occupation.apothecary`, `occupation.blacksmith`, `occupation.boatwright`, `occupation.bowyer`, `occupation.bronze_smith`, `occupation.carpenter`, `occupation.farmer`, `occupation.healer`, `occupation.hunter`, `occupation.mason`, `occupation.miner`, `occupation.potter`, `occupation.printer`, `occupation.scribe` and 2 more).  
Era: 1.

### event.tech_spread

- {date}, {civ} learned {tech} from {from}.
- `captured`: {date}, {civ} learned {tech} from the craftsmen of {from} it had conquered.

Roles: `civ` (entity); `from` (entity).  
Details: `tech_key` (key: `tech.academies`, `tech.astronomy`, `tech.banking`, `tech.blast_furnace`, `tech.bronze_casting`, `tech.canals`, `tech.castles`, `tech.clockwork`, `tech.coinage`, `tech.compass`, `tech.crop_rotation`, `tech.crossbow`, `tech.deep_shafts`, `tech.fine_glass` and 12 more); `variant` (maybe key: `captured`).  
Era: 1.

### event.theft_foiled

- {date}, {figure} was caught trying to steal {artifact} from {victim}.

Roles: `artifact` (artifact); `figure` (figure); `victim` (entity or figure).  
Era: 1.

### event.took_position

- {date}, {figure} became {position} of {civ}.

Roles: `civ` (entity); `figure` (figure).  
Details: `position_key` (key: `position.hold_lord`, `position.monarch`, `position.warchief`, `position.warden`).  
Era: 0.

### event.trade_route_closed

- {date}, the {good} trade from {site} in {from} to {civ} ended because of {cause}.

Roles: `civ` (entity); `from` (entity); `site` (site).  
Details: `cause_key` (key: `cause.hostility`, `cause.no_profit`, `cause.realm_fell`, `cause.site_lost`, `cause.war`); `good_key` (key: `fuel.coal`, `gem.emerald`, `gem.quartz`, `gem.ruby`, `gem.sapphire`, `good.food`, `mineral.clay`, `mineral.obsidian`, `mineral.salt`, `ore.copper`, `ore.gold`, `ore.iron`, `ore.silver`, `ore.tin`).  
Era: 1.

### event.trade_route_opened

- {date}, merchants began carrying {good} from {site} in {from} to {market} in {civ}.
- `steward`: {date}, {figure}, steward of {from}, opened a route for {good} from {site} to {market} in {civ}.

Roles: `civ` (entity); `figure` (maybe figure); `from` (entity); `market` (site); `site` (site).  
Details: `good_key` (key: `fuel.coal`, `gem.emerald`, `gem.quartz`, `gem.ruby`, `gem.sapphire`, `good.food`, `mineral.clay`, `mineral.obsidian`, `mineral.salt`, `ore.copper`, `ore.gold`, `ore.iron`, `ore.silver`, `ore.tin`); `variant` (maybe key: `steward`).  
Era: 1.

### event.treasury_empty

- {date}, the treasury of {civ} ran dry, and the soldiers went unpaid.

Roles: `civ` (entity).  
Era: 1.

### event.treasury_restored

- {date}, {civ} paid off all debts and filled the treasury again.

Roles: `civ` (entity).  
Era: 1.

### event.tribulation_death

- {date}, {figure} reached for the stage of {stage} near {site}, and the lightning of heaven left only ash.

Roles: `figure` (figure).  
Details: `stage_key` (key: `stage.core`, `stage.foundation`, `stage.soul`, `stage.threshold`).  
Era: 1.

### event.truth_told

- `murder`: {date}, with {culprit} dead, {figure} told at last who had murdered {victim}.
- `theft`: {date}, with {culprit} dead, {figure} told at last who had robbed {victim}.
- `lie`: {date}, with {culprit} dead, {figure} told at last that {victim} had been innocent.
- `lie_own`: {date}, with {culprit} dead, {figure} told at last of the lie, and nobody was left to answer for it.

Roles: `culprit` (figure); `figure` (figure); `victim` (entity or figure).  
Details: `variant` (key: `lie`, `lie_own`, `murder`, `theft`).  
Era: 1.

### event.uprising

- {date}, {site} rose against {civ} under {figure}, in memory of {old_civ}.

Roles: `civ` (entity); `figure` (figure); `old_civ` (entity); `site` (site).  
Era: 1.

### event.uprising_crushed

- {date}, {civ} put down the uprising of {figure} at {site}; {deaths} people died.

Roles: `civ` (entity); `figure` (figure); `site` (site).  
Details: `deaths` (number).  
Era: 1.

### event.usurpation

- {date}, {usurper} overthrew and killed {figure}, ruler of {civ}.

Roles: `civ` (entity); `figure` (figure); `usurper` (figure).  
Era: 0, 1.

### event.vision

- {date}, {god}, the god of {domain}, appeared to {figure} of {civ} in a vision.

Roles: `civ` (entity); `figure` (figure); `god` (entity).  
Details: `domain_key` (key: `domain.death`, `domain.forge`, `domain.harvest`, `domain.healing`, `domain.hearth`, `domain.stars`, `domain.storm`, `domain.war`, `domain.wild`).  
Era: 1.

### event.vow

- `avenge`: {date}, {figure} stood over the body of {slain} and swore that {target} would answer for it, however long it took.
- `avenge_child`: {date}, {figure}, still a child, learned the name of {target}, who had killed {slain}, and swore never to forget it.
- `return`: {date}, {figure} took a handful of earth at the border of {civ} and swore to bring it back.
- `peace`: {date}, {figure} buried {slain} and swore that {civ} and {to} would one day have peace.
- `return_proud`: {date}, {figure} looked back at {civ} from the road and swore that one day the gate would be opened from the inside.
- `avenge_late`: {date}, {figure} stood at the grave of {slain} and swore that {target} would answer for it, however long it took.

Roles: `civ` (maybe entity); `figure` (figure); `slain` (maybe figure); `target` (maybe figure); `to` (maybe entity).  
Details: `goal_key` (key: `goal.avenge`, `goal.peace`, `goal.return`); `variant` (key: `avenge`, `avenge_child`, `peace`, `return`, `return_proud`).  
Era: 1.

### event.vow_kept

- `avenge`: {date}, with {target} dead, the vow of {figure} was kept.
- `return`: {date}, {figure} came home to {civ} and put the handful of earth back where it belonged.
- `return_forgiven`: {date}, {ruler}, who had sent {figure} away, opened the gate of {civ} to them again. {figure} put the handful of earth back where it belonged.
- `peace`: {date}, {civ} and {to} opened their borders to each other. It was the work of {figure}, who had sworn it at a grave.
- `return_proud`: {date}, the gate of {civ} was opened from the inside, and {figure} walked in without a word.

Roles: `civ` (maybe entity); `figure` (figure); `ruler` (maybe figure); `target` (maybe figure); `to` (maybe entity).  
Details: `variant` (key: `avenge`, `peace`, `return`, `return_forgiven`, `return_proud`).  
Era: 1.

### event.vow_left

- `child`: {date}, {figure} looked at {child} asleep and saw another child who would have to swear one day. {figure} let {target} live.
- `old`: {date}, {figure} noticed that a whole day had passed without a thought of {target}. {figure} was old, and let the vow go.
- `spared`: {date}, {figure} had {target} on the ground and the blade at their throat, and could not do it. {figure} walked away.
- `settled`: {date}, {figure} poured the handful of earth from {from} into a garden in {civ}, and stopped waiting.
- `weary`: {date}, {civ} and {to} were at war again, and {figure} no longer believed that anyone wanted peace.
- `settled_proud`: {date}, someone in {civ} asked {figure} about {from}, and {figure} said that it was a place like any other.

Roles: `child` (maybe figure); `civ` (maybe entity); `figure` (figure); `from` (maybe entity); `target` (maybe figure); `to` (maybe entity).  
Details: `variant` (key: `child`, `old`, `settled`, `settled_proud`, `spared`, `weary`).  
Era: 1.

### event.vow_lost

- `robbed`: {date}, {figure} heard that {target} was dead, and not by the hand that had sworn it. Nothing was left to do.
- `fallen`: {date}, {civ} was no more, and {figure} had no home to go back to.
- `no_peace`: {date}, {civ} was no more, and the peace that {figure} had sworn to make had nobody left to keep it.

Roles: `civ` (maybe entity); `figure` (figure); `target` (maybe figure).  
Details: `variant` (key: `fallen`, `no_peace`, `robbed`).  
Era: 1.

### event.vow_price

- `office`: {date}, {figure} gave up the office of {position} in {civ}, because the vow left no room for it.
- `friend`: {date}, {other} begged {figure} to let the vow go. They parted in anger, and the friendship was over.
- `child`: {date}, {figure} came home after months away, and {other}, whose parent had thought only of the vow, would not speak to them.
- `spouse`: {date}, {other} asked {figure} to choose between the vow and their life together. {figure} did not answer, and that was the answer.

Roles: `civ` (maybe entity); `figure` (figure); `other` (maybe figure).  
Details: `position_key` (maybe key: `position.champion`, `position.high_priest`, `position.marshal`, `position.steward`); `variant` (key: `child`, `friend`, `office`, `spouse`).  
Era: 1.

### event.vow_refused

- {date}, {figure} came to the gate of {civ} and asked to be let in. {ruler} said no.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Era: 1.

### event.war_declared

- {date}, {attacker} went to war against {defender} over {cause}, beginning {war}.

Roles: `attacker` (entity); `defender` (entity).  
Details: `cause_key` (key: `cause.border`, `cause.broken_oath`, `cause.claim`, `cause.envy`, `cause.faith`, `cause.false_god`, `cause.fields`, `cause.food_raid`, `cause.groves`, `cause.holy_site`, `cause.old_betrayal`, `cause.pasture`, `cause.plunder`, `cause.refused_grain` and 5 more).  
Era: 0, 1.

### event.war_joined

- {date}, {ally} joined {war} on the side of {side}.

Roles: `ally` (entity); `side` (entity).  
Era: 1.

### event.way_of_life_changed

- {date}, most of {civ} no longer lived by {old} but by {new}.

Roles: `civ` (entity).  
Details: `new_key` (key: `livelihood.deep_farming`, `livelihood.farming`, `livelihood.fishing`, `livelihood.gathering`, `livelihood.herding`, `livelihood.hunting`); `old_key` (key: `livelihood.deep_farming`, `livelihood.farming`, `livelihood.fishing`, `livelihood.gathering`, `livelihood.herding`, `livelihood.hunting`).  
Era: 1.

### event.won_favour

- {date}, {figure} won the favour of {ruler} of {civ}.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure).  
Era: 1.

### event.work_began

- `gatherer`: {date}, {species} learned which roots and berries of the {biome} of {region} feed and which ones kill. It was the first work anyone did.
- `hunter`: {date}, {species} sharpened sticks and went after the herds of {region} together. Those who had only gathered became hunters too.
- `fire_keeper`: {date}, lightning set a tree of {region} on fire, and someone among {species} did not run away. From then on one of them always watched the flame.
- `flint_knapper`: {date}, {species} found that a broken stone cuts, and some of them did nothing else but break stones well.
- `tanner`: {date}, {species} learned to scrape and smoke hides, and could live where it is cold.
- `healer`: {date}, someone among {species} set a broken leg instead of leaving the wounded behind. The bone grew together, and others came to learn it.
- `singer`: {date}, {species} began to sing the names of the dead at the fire, and those who knew the most names no longer had to hunt.
- `potter`: {date}, {species} left wet clay too near a fire, and found it hard as stone in the morning. Now food could be kept.
- `weaver`: {date}, {species} twisted plant fibres into thread and thread into cloth, and hung the first loom from a branch.
- `carpenter`: {date}, {species} joined two beams without a rope, and built the first house that outlived its builder.
- `brewer`: {date}, a forgotten jar of wet grain began to foam. All the same {species} drank it, and asked for more.
- `boatwright`: {date}, {species} no longer hollowed out trees but bent planks over ribs, and their boats came back from farther away.
- `trader`: {date}, someone among {species} walked to a strange village with cloth on their back and came home alive, with salt. It was the first market.

Roles: `species` (species).  
Details: `biome_key` (key: `biome.desert`, `biome.grassland`, `biome.jungle`, `biome.mountain`, `biome.savanna`, `biome.shrubland`, `biome.taiga`, `biome.temperate_forest`, `biome.temperate_rainforest`, `biome.tundra`); `region_id` (number); `variant` (key: `boatwright`, `brewer`, `carpenter`, `fire_keeper`, `flint_knapper`, `gatherer`, `healer`, `hunter`, `potter`, `singer`, `tanner`, `trader`, `weaver`); `work_key` (key: `occupation.boatwright`, `occupation.brewer`, `occupation.carpenter`, `occupation.fire_keeper`, `occupation.flint_knapper`, `occupation.gatherer`, `occupation.healer`, `occupation.hunter`, `occupation.potter`, `occupation.singer`, `occupation.tanner`, `occupation.trader`, `occupation.weaver`).  
Era: 2.

### event.work_given_up

- {date}, the last {work} of {civ} put down their tools. The {new_work} had taken their place.

Roles: `civ` (entity).  
Details: `new_work_key` (key: `occupation.bronze_smith`); `work_key` (key: `occupation.flint_knapper`).  
Era: 1.

### event.work_taken_up

- {date}, the first {work} set to work in {site}, a trade that {civ} had not known before.

Roles: `civ` (entity); `site` (site).  
Details: `work_key` (key: `occupation.apothecary`, `occupation.armourer`, `occupation.banker`, `occupation.blacksmith`, `occupation.boatwright`, `occupation.bowyer`, `occupation.bronze_smith`, `occupation.castle_builder`, `occupation.clockmaker`, `occupation.crossbow_maker`, `occupation.farmer`, `occupation.fisher`, `occupation.flint_knapper`, `occupation.founder` and 23 more); `worker_key` (key: `worker.apothecary`, `worker.armourer`, `worker.banker`, `worker.blacksmith`, `worker.boatwright`, `worker.bowyer`, `worker.bronze_smith`, `worker.castle_builder`, `worker.clockmaker`, `worker.crossbow_maker`, `worker.farmer`, `worker.fisher`, `worker.flint_knapper`, `worker.founder` and 23 more).  
Era: 1.

### event.works_built

- {date}, {ruler} of {civ} spent a fortune from the treasury on {work} in {site}.
- `no_ruler`: {date}, {civ} spent a fortune from the treasury on {work} in {site}.

Roles: `civ` (entity); `ruler` (figure); `site` (site).  
Details: `work_key` (key: `work.hall`, `work.road`, `work.temple`, `work.walls`).  
Era: 1.

### event.wrongly_blamed

- `enemy`: {date}, {civ} wanted a murderer, and blamed {figure} for the death of {victim}. They had been enemies, and that was proof enough.
- `ruler`: {date}, {civ} wanted a murderer, and blamed {figure} for the death of {victim}. There was no proof, but {ruler} had been looking for a reason.

Roles: `civ` (entity); `figure` (figure); `ruler` (figure); `victim` (figure).  
Details: `variant` (key: `enemy`, `ruler`).  
Era: 1.


## Story seeds

Open tensions that a game can pick up. The parties are in `story_seed_party`. "Maybe" marks what is not always there.

### seed.beast_hoard

- {artifact} lies in the hoard at {site}.

Roles: `artifact` (artifact); `site` (site).  
Era: 0, 1.

### seed.beast_threat

- {beast} still haunts {site} and threatens {civ}.

Roles: `beast` (figure); `civ` (entity); `site` (site).  
Era: 0, 1.

### seed.blood_feud

- {avenger} has sworn to avenge {slain} on {enemy}.

Roles: `avenger` (figure); `enemy` (entity); `slain` (figure).  
Era: 1.

### seed.border_dispute

- {claimant} wants {site} back from {holder}.

Roles: `claimant` (entity); `holder` (entity); `site` (site).  
Era: 0, 1.

### seed.heaven_challenger

- {challenger} stands at the threshold of heaven and watches the throne of {god}.

Roles: `challenger` (figure); `god` (entity).  
Era: 1.

### seed.lost_relic

- {artifact} still lies lost at {site}.
- `wilds`: {artifact} still lies lost in the wilds.

Roles: `artifact` (artifact); `site` (site).  
Details: `cell_x` (number); `cell_y` (number).  
Era: 0, 1.

### seed.mad_cultivator

- {figure}, driven mad by the path of ascension, still roams near {site}.

Roles: `figure` (figure); `site` (site).  
Era: 1.

### seed.ongoing_war

- {attacker} and {defender} are still fighting {war}.

Roles: `attacker` (entity); `defender` (entity); `war` (collection).  
Era: 1.

### seed.personal_feud

- {figure} and {rival} are sworn enemies, and one of them will not live to see it end.

Roles: `figure` (figure); `rival` (figure).  
Era: 1.

### seed.religious_split

- {faith} and {old_faith} struggle for the faithful of {civ}.

Roles: `civ` (entity); `faith` (entity); `old_faith` (entity).  
Era: 0, 1.

### seed.rival_claimant

- {claimant} still claims the throne of {civ} from {ruler}.

Roles: `civ` (entity); `claimant` (figure); `ruler` (figure).  
Era: 0, 1.

### seed.stolen_relic

- {claimant} wants {artifact} back from {holder}.

Roles: `artifact` (artifact); `claimant` (entity); `holder` (entity or figure).  
Era: 0, 1.

## Going on with the history

A saved world holds what happened, not the dice of what comes next. So a history goes on by being played again from its seed, which
always gives the same one:

```csharp
WorldPackage later = WorldBuilder.Continue(world, years: 5);
```

or `historygen continue worlds/12345 worlds/12345-later 5`. All that happened before stays as it was, and every id of an event, figure,
site, entity, artifact and dynasty stays the same, so a game can keep them in its own saves. What stands at the end of the story is
written anew: who holds an office, where the borders are, what the markets ask, and which story seeds are open.

This needs the same `generator_version`. Another version may give another history, so `Continue` refuses it.

A game that runs for long keeps the history in memory instead. `new Chronicle(state)` begins one, `Advance()` plays one month, and
`HistoryRows.Build(state)` gives the tables at any time. `Chronicle.Fate` lets a player change what happens. Then a saved game is
the seed and what the player did, and is loaded by playing it again; `Game.Fate` does this.

## Questions a game asks

Which realms live, and who rules them?

```sql
SELECT r.entity_id, r.name_slots, p.position_key, f.figure_id, f.name_slots
FROM entity r
JOIN position_held p ON p.entity_id = r.entity_id AND p.end_year IS NULL
    AND p.position_key IN ('position.monarch', 'position.hold_lord', 'position.warden', 'position.warchief')
JOIN figure f ON f.figure_id = p.figure_id
WHERE r.type = 'entity.civilization' AND r.ended_event_id IS NULL;
```

What lies near the cell 60, 60?

```sql
SELECT site_id, type, state, name_slots, owner_entity_id, cell_x - 60 AS east, cell_y - 60 AS south
FROM site
ORDER BY (cell_x - 60) * (cell_x - 60) + (cell_y - 60) * (cell_y - 60)
LIMIT 5;
```

What do the people of a site do for a living?

```sql
SELECT occupation_key, workers FROM site_occupation WHERE site_id = 1 ORDER BY workers DESC;
```

Whose land is the cell 60, 60?

```sql
SELECT entity_id FROM territory_run WHERE cell_y = 60 AND 60 BETWEEN x0 AND x1;
```

Which realms hate each other most, and who are they?

```sql
SELECT n.standing, n.since_year, a.name_slots, b.name_slots
FROM entity_relation n
JOIN entity a ON a.entity_id = n.a_entity_id
JOIN entity b ON b.entity_id = n.b_entity_id
ORDER BY n.standing
LIMIT 5;
```

What do two realms have against each other?

```sql
SELECT e.event_id, e.year, e.type
FROM event e
JOIN event_participant a ON a.event_id = e.event_id AND a.kind = 'entity' AND a.ref_id = 1
JOIN event_participant b ON b.event_id = e.event_id AND b.kind = 'entity' AND b.ref_id = 2
WHERE e.importance >= 40
ORDER BY e.event_id DESC;
```

Which god does each realm pray to?

```sql
SELECT r.entity_id, faith.name_slots, god.name_slots, json_extract(god.values_json, '$.domain')
FROM entity r
JOIN realm_faith now ON now.entity_id = r.entity_id
    AND now.year = (SELECT MAX(year) FROM realm_faith WHERE entity_id = r.entity_id)
JOIN entity faith ON faith.entity_id = now.faith_entity_id
JOIN json_each(faith.values_json, '$.gods') g
JOIN entity god ON god.entity_id = g.value
WHERE r.ended_event_id IS NULL;
```

Why did an event happen? All that led to it, back to the first cause:

```sql
WITH RECURSIVE why(event_id) AS (
    SELECT MAX(event_id) FROM event WHERE type = 'event.war_declared'
    UNION
    SELECT c.cause_event_id FROM event_cause c JOIN why USING (event_id))
SELECT e.year, e.month, e.type FROM why JOIN event e USING (event_id) ORDER BY e.event_id;
```

Which relics are free to find, in a ruin, in a lair or lost in the wild?

```sql
SELECT a.artifact_id, a.type, a.name_slots, a.last_cell_x, a.last_cell_y, s.site_id, s.type
FROM artifact a
LEFT JOIN site s ON a.holder_kind = 'site' AND s.site_id = a.holder_id
WHERE a.holder_kind IS NULL OR s.owner_entity_id IS NULL AND s.site_id IS NOT NULL;
```

