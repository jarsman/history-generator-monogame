# The base game

What `Game.Base` becomes after 1.0, and how it grows without touching the generator's
promise. The gameplay has a version of its own; the chronicle learning about the base
is a separate matter for 2.0 (#66). This is a plan, not a schedule.

## What is there now

A proof, not a whole game. `BaseGame` takes everything from a world package:

- `FindSpots` proposes four kinds of place — fertile (soil and water), rich (ore, stone
  or salt), border (between two realms that cannot stand each other) and ruin (beside a
  ruin) — scored by the land, the resources and how far the nearest towns are.
- `Explore` tells who and what is around: the owner, the resources in the ground, the four
  nearest realms with their ruler, people, livelihood, faith, gods and grudge, the nearest
  ruin with its fall and relics, the nearest beast and lair, and open rumours.
- `Advance` lets the history go on five years and says what it brought — the land changing
  hands, rulers, people, standings, realms falling, and the great deeds nearby.

The base is a passive observer: it reads the world, but the history does not know it is
there, so its neighbours do not react to it.

## The core loop

Found a base, build and manage it, let the years pass, respond to what the world brings,
and grow toward a goal.

## What it adds

1. **A base of its own** — people, food and material stores, and the buildings raised.
   New rules in `Game.Base`, on whole numbers, deterministic like the core.
2. **Buildings** — farm, quarry, lumber camp, smelter, warehouse, wall, shrine and the
   like, each with a cost, hands needed, what it yields and what must stand first. They
   follow the land: a quarry needs stone nearby, a farm needs soil.
3. **Work and want** — each year the hands and buildings and the land around yield
   resources, and the people eat. Worked out from the world and the base together.
4. **What the player does** — build, set hands to work, clear land, and trade with the
   neighbours `Explore` already names.
5. **The world as the source of events** — the news `Advance` already gathers (wars,
   realms falling, beasts, rulers changing) becomes what the base answers: a war cuts
   trade, a beast raids, a ruin's relic may be fetched. The base answers locally; the
   chronicle is not changed.
6. **Threat and defense** — beasts and raids harm the base; walls and a garrison defend
   it, settled from the world and the base together.
7. **Goals and endings** — as Fate has destinies: grow into a town, last so many years,
   fetch a relic, become a power in the region.

## Where 2.0 begins

The neighbours reacting to the base as a party — trading with it, fearing it, going to
war with it — and the base appearing in the history, write the chronicle. That is #66 and
waits for 2.0. Until then the world is a fixed, deterministic backdrop the base answers.

## Rules of the game

- `Game.Base` stays the rules only, without drawing; `Client` draws. It has a
  `RulesVersion` of its own, raised when the same play gives another result, independent
  of the generator's 1.x and 2.0.
- The buildings and their numbers live in `Game.Base`'s own data, **not in `data/defs`**.
  `data/defs` is the world's generation and is held against the frozen reference world; a
  file added there would break the freeze. Kept apart, the world package and the references
  are untouched.
- A save is the seed, the site, the things done and the year — as Fate saves the seed and
  the answers. Playing it again makes the world anew and replays what was done.
- All maths on whole numbers; the same play gives the same base everywhere.

## The slices

1. **Found and survive** — the base's state, farm and quarry and warehouse, work and want,
   and building. Found a base, raise it, live.
2. **Hands and trade** — setting hands to work, more buildings, trade with the neighbours.
3. **Threat and goal** — beasts and raids, walls and garrison, and the goals and endings.

Then 2.0: the chronicle learns of the base (#66).

## Testing

`BaseTests` grows with the rules. The gameplay must not leak into the world's generation:
the frozen hashes of the worlds, backstories, chronicles and legends stay the same.
