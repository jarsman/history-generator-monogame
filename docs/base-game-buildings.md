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

Their skill sets the quality and speed; their loyalty the willingness. Commissioning builds
the relationship — or strains it if forced.

## The materials (real resources)

From the land (`cell_resource`, and the biome/geology): **ore** (iron, copper, tin, silver,
gold), **clay**, **salt**, **coal** (fuel), **gems**; **wood** from the forest and **stone**
from the ground. A building costs what the land near the base can give — a smithy needs ore
and coal, a mason's wall needs stone.

## The set

| Building | The need (from the story) | Builder | Cost | Enables | Remembers |
|---|---|---|---|---|---|
| **House** | refugees / growth need shelter | carpenter | wood, labor, land | shelter → loyalty; the family drama under a roof | who was sheltered |
| **Hall** | gather allies, make peace | carpenter → mason | wood + stone, labor, land | `event.feast` — alliances, rivalries, peace, or a murder plot | the feasts, the plots |
| **Granary** | a lean year, food security | carpenter → mason | wood + stone, labor | `event.granary_opened` / `granary_shut` — open, shut, ask, or take | the famine choices |
| **Shrine** | a crisis of faith, honor the dead / gods | mason | stone, labor; a rival faith's anger | `event.pilgrimage` — pilgrims, new people, perhaps one who knows a secret | the pilgrims, the whispers |
| **Wall** | a threat — beast, raid, Sharok | castle_builder | stone, much labor; displacement | defends against `event.raid`; decides the siege | the sieges |
| **Smithy** | tools, weapons, a relic | blacksmith / bronze_smith / goldsmith | ore + coal, labor | crafts and relics — the maker's masterwork | what was forged |
| **Market** | trade, wealth | carpenter → mason | wood + stone, labor; trade relations | caravans, trade, strangers | the deals |
| **Mine / quarry** | materials to build with | miner | labor, the land's deposit | ore and stone drawn out (the `mine_hall`) | what was dug |

## The social cost

Every building costs more than materials:

- **Labor** — the builder's time, which they cannot spend elsewhere; forced labor breeds
  resentment.
- **Land** — building on someone's land makes a grudge; a wall may displace a family.
- **Goodwill** — a shrine may anger a rival faith; a market binds you to traders; sheltering
  an exile angers the realm that exiled them.

The cost is paid in relationships, and it turns the story.

## Buildings remember

What happened in a place is told (the Legends' place-pages): the hall where the murder was
plotted, the shrine where the secret was whispered, the granary that was shut in the lean
year. A building accumulates a history and becomes a character in the tale.

## Building pursues the plot

Gargra cannot fight Sharok, so he builds: **houses** for the refugees (loyalty), a **hall** to
gather the wronged (alliances), a **shrine** that draws the pilgrim who knows Sharok's secret
(the lever), a **wall** against the raid, a **granary** against the lean year. The vow is
worked through building.

## Freeze-safe

The set lives in `Game.Base`'s own data, not `data/defs`; it reads the world's occupations and
resources but writes nothing into the chronicle. The frozen hashes stay the same; `BaseTests`
grows. The same seed and play give the same buildings and the same stories.
