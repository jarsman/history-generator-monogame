# The building set

The buildings of the base game, each a social act that answers a need the story creates and
enables the next drama. This is the concrete set behind [the plan](base-game-plan.md)'s
"building, the story-engine," used by [the Gargra scenario](base-game-first-scenario.md).
It is `Game.Base`'s own data, not `data/defs`.

## The builders (real occupations)

Building is commissioned from a person, and the occupations already exist:

- **carpenter** → **mason** → **castle_builder** → **siege_engineer** — the builder line,
  each growing from the one before.
- **miner** — digs the ore and stone.
- **blacksmith / bronze_smith / goldsmith** — forge tools, weapons, relics.
- **potter, weaver** — the lesser crafts.
- **farmer, herder, fisher, mushroom_grower** — work the land and the deep for food.

Their skill sets the quality and speed; their loyalty the willingness. Commissioning builds
the relationship — or strains it if forced.

## The materials (real resources)

From the land (`cell_resource`, and the biome/geology): **ore** (iron, copper, tin, silver,
gold), **clay**, **salt**, **coal** (fuel), **gems**; **wood** from the forest and **stone**
from the ground. A building costs what the land near the base can give — a smithy needs ore
and coal, a mason's wall needs stone, a farm needs fertile soil and seed.

## The set

| Building | The need (from the story) | Builder | Cost | Enables | Remembers |
|---|---|---|---|---|---|
| **House** | refugees / growth need shelter | carpenter | wood, labor, land | shelter → loyalty; the family drama under a roof | who was sheltered |
| **Hall** | gather allies, make peace | carpenter → mason | wood + stone, labor, land | `event.feast` — alliances, rivalries, peace, or a murder plot | the feasts, the plots |
| **Farm** | feed the community; the basis of survival | farmer | fertile land (grassland best, near a river), labor, seed | `good.food`; the harvest feasts; the lean year | the harvests, the lean years, the boundary disputes |
| **Deep farm** | food where nothing grows above | mushroom_grower | mountain / glacier / tundra, labor, spores | `good.food` (hardy, drought-proof); the deep feasts (`feast_lamps`, `feast_deep_ale` → peace) | the deep harvests |
| **Granary** | a lean year, food security | carpenter → mason | wood + stone, labor | `event.granary_opened` / `granary_shut` — open, shut, ask, or take | the famine choices |
| **Shrine** | a crisis of faith, honor the dead / gods | mason | stone, labor; a rival faith's anger | `event.pilgrimage` — pilgrims, new people, perhaps one who knows a secret | the pilgrims, the whispers |
| **Wall** | a threat — beast, raid, Sharok | castle_builder | stone, much labor; displacement | defends against `event.raid`; decides the siege | the sieges |
| **Smithy** | tools, weapons, a relic | blacksmith / bronze_smith / goldsmith | ore + coal, labor | crafts and relics — the maker's masterwork | what was forged |
| **Market** | trade, wealth | carpenter → mason | wood + stone, labor; trade relations | caravans, trade, strangers | the deals |
| **Mine / quarry** | materials to build with | miner | labor, the land's deposit | ore and stone drawn out (the `mine_hall`) | what was dug |

## Crops and the lean year

The farm is not a number that ticks up food; it is a season and a risk, and it generates
stories:

- **Crops follow the land.** What grows depends on the biome and fertility (grassland best,
  then temperate forest, savanna…) and the river. Plant what the land gives; a farm on poor
  soil is a hungry farm.
- **The seasons are feasts.** The first furrow (sowing) and the last sheaf (harvest) are the
  farming feasts: the first furrow makes friends (`custom.feast_first_furrow`), the last
  sheaf can turn to quarrel (`custom.feast_last_sheaf`). The harvest is a social event, not
  just a yield.
- **The lean year.** Drought or blight fails the crop → `event.famine` → the granary choice
  (open, shut, ask a neighbour, or take by force). The farm is why the granary matters; a
  stored harvest is a choice saved for the lean year.
- **The boundary stone.** The farming law: whoever moves a boundary stone loses a hand
  (`custom.law_boundary`). Disputes over fields turn the story — a neighbour's encroachment,
  a grudge, a judgment.
- **The deep crops.** Dwarves farm the deep (`livelihood.deep_farming`, the mushroom_grower):
  mushrooms in mountain, glacier and tundra, hardy against drought. A different food and a
  different feast (lamps and deep ale make peace), for a community where nothing grows above.

## The social cost

Every building costs more than materials:

- **Labor** — the builder's time, which they cannot spend elsewhere; forced labor breeds
  resentment.
- **Land** — building on someone's land makes a grudge; a wall may displace a family; a farm
  encloses a field that was another's.
- **Goodwill** — a shrine may anger a rival faith; a market binds you to traders; sheltering
  an exile angers the realm that exiled them.

The cost is paid in relationships, and it turns the story.

## Buildings remember

What happened in a place is told (the Legends' place-pages): the hall where the murder was
plotted, the shrine where the secret was whispered, the granary that was shut in the lean
year, the field whose boundary stone was moved. A building accumulates a history and becomes
a character in the tale.

## Building pursues the plot

Gargra cannot fight Sharok, so he builds: **houses** for the refugees (loyalty), a **farm** to
feed the growing community, a **hall** to gather the wronged (alliances), a **shrine** that
draws the pilgrim who knows Sharok's secret (the lever), a **wall** against the raid, a
**granary** against the lean year. The vow is worked through building.

## Freeze-safe

The set lives in `Game.Base`'s own data, not `data/defs`; it reads the world's occupations and
resources but writes nothing into the chronicle. The frozen hashes stay the same; `BaseTests`
grows. The same seed and play give the same buildings and the same stories.
