# The base game

What `Game.Base` becomes after 1.0. Its heart is the stories between individuals —
friendship and betrayal, marriage and murder, vows and secrets. And building is how those
stories are made: you raise the halls, shrines, granaries and walls that gather people,
answer their needs and set the drama in motion. Building is not a spreadsheet beside the
story; it is the story's engine. The gameplay has a version of its own; the chronicle
learning about the base is a separate matter for 2.0 (#66). This is a plan, not a schedule.

See also the [CK3-style variant](base-game-ck3.md) — character-first intrigue (schemes,
hooks, secrets) and the dynasty arc at community scale — and the first-playable scenarios
by race: [orc](base-game-first-scenario.md), [dwarf](base-game-scenario-dwarf.md),
[elf](base-game-scenario-elf.md), [human](base-game-scenario-human.md).

## Why this direction

The generator's strength is people. The chronicle already makes figures with character,
kin, friends, rivals, vows, secrets and goals, and the Legends tell their tales —
usurpers, thieves, schemers, avengers, those who became gods. The base game brings that
drama down to a single community and lets the player live among it. Rather than manage
abstract resources, the player tends a community of individuals and the stories that grow
between them — and builds the places where those stories happen.

## What is there now

A proof, not a whole game. `BaseGame` takes everything from a world package:

- `FindSpots` proposes four kinds of place — fertile, rich, border and ruin — scored by
  the land, the resources and how far the nearest towns are.
- `Explore` tells who and what is around: the owner, the resources in the ground, the four
  nearest realms with their ruler, people, livelihood, faith, gods and grudge, the nearest
  ruin and beast, and open rumours. The individuals are already half there.
- `Advance` lets the history go on five years and says what it brought.

The base is a passive observer: it reads the world, but the history does not know it is
there, so its neighbours do not react to it.

## The core loop

Gather people to the base, build to answer their needs, live among them and nudge the
crossroads of their relationships, let the years pass, and watch the stories that emerge —
the building and the drama feeding each other.

## What it adds

1. **People, not counters** — the base is peopled by individuals drawn from the world
   around it: exiles, wanderers, refugees, the disgraced, the ambitious, each with the
   character, kin, friends, rivals and goal the world already gives. They come to the base
   for a reason the chronicle itself knows — a death, a disgrace, a vow, hunger.
2. **The stories between them** — the same drama the chronicle makes unfolds in the
   community: friendship and quarrel, marriage and betrayal, murder and vengeance, vows
   kept and broken, secrets learned and told, ascension. This is the substance of the game.
3. **The player as a presence** — as in Fate, the player nudges at crossroads, but
   relational ones: whom to trust, whether to reveal a secret, whether to avenge a killing,
   whom to shelter, whom to marry. Each nudge turns a story. You are a *person who founds and
   leads the community* — a local leader, not an abstract manager or a king; the same person
   the [CK3 variant](base-game-ck3.md) calls a "local lord".
4. **The telling** — the game tells the stories that emerge, reusing the Legends and Tales
   machinery: the tales of the base's people, their sagas, and what remained open.
5. **Building, the story-engine** — building is a core verb, not a backdrop, and every
   building is a social act:
   - *Needs arise from the story* — refugees need houses, a threat a wall, a lean year a
     granary, a crisis of faith a shrine. The plot demands building; you choose how to answer.
   - *Building is a social act* — you commission a person (carpenter, mason, smith — the
     occupations already exist); their skill sets the quality, their loyalty the willingness.
     You pay materials from the land, labor (their time), and a social cost: building on
     someone's land makes a grudge, a shrine may anger a rival faith, forced labor breeds
     resentment.
   - *Buildings enable stories* — a hall hosts feasts (alliances, rivalries, peace, or a
     murder plot); a shrine draws pilgrims (new people, perhaps one who knows a secret); a
     wall decides a raid; a granary creates the lean-year choice; a workshop yields crafts
     and relics.
   - *Buildings remember* — what happened in a place is told (the Legends' place-pages): the
     hall where the murder was plotted, the shrine where the secret was whispered. A building
     accumulates a history and becomes a character.
   - *Building pursues the plot* — Gargra cannot fight Sharok, so he builds the community
     that can challenge him: shelters refugees for loyalty, raises a hall to gather allies,
     builds a shrine that draws the pilgrim who knows the secret. The vow is worked through
     building.
   The concrete [building set](base-game-buildings.md) lists each building's need, builder,
   cost, and the stories it enables.
6. **The world beyond** — the news `Advance` gathers (wars, realms falling, beasts) reaches
   the community as pressure on its people: a war takes a son, a fallen realm sends refugees,
   a beast threatens the fold. The world is the weather; the people are the story.
7. **Goals and endings** — tied to the stories: a vow fulfilled, a feud ended, a line raised
   to a throne, a secret laid to rest, a community that endures.

## Where 2.0 begins

The base's people entering the world's chronicle, and the neighbours reacting to the base
as a party, write the history. That is #66 and waits for 2.0. Until then the world's people
and their existing stories are read from the package, and the base's own community drama is
`Game.Base`'s own simulation, kept apart from the chronicle.

## Rules of the game

- `Game.Base` stays the rules only, without drawing; `Client` draws. It has a
  `RulesVersion` of its own, raised when the same play gives another result, independent of
  the generator's 1.x and 2.0.
- The community's own drama is generated by `Game.Base`'s rules, reusing the core's notions
  of character and tie where they fit, but writing nothing into the world's chronicle. The
  world's people and their stories are read from the package.
- The people, the buildings and their numbers live in `Game.Base`'s own data, **not in
  `data/defs`**. `data/defs` is the world's generation and is held against the frozen
  reference world; a file added there would break the freeze. Kept apart, the world package
  and the references are untouched.
- A save is the seed, the site, the things done and the year — as Fate saves the seed and
  the answers. Playing it again makes the world anew and replays what was done.
- All maths on whole numbers; the same play gives the same stories everywhere.

## The slices

1. **[People and their tales](base-game-people-and-tales.md)** — people the base from the
   world's figures; surface their character, ties and existing stories (read the chronicle
   and the Legends). The player meets individuals and learns their dramas.
2. **[A community's drama](base-game-community-drama.md)** — the base's own people and the
   stories between them (`Game.Base`'s interpersonal rules); the player nudges relational
   crossroads and builds to answer the community's needs; the game tells the emerging tales.
3. **[Endings](base-game-goals-and-endings.md)** — goals and endings tied to the stories, and
   the world's pressures.

Then 2.0: the chronicle learns of the base (#66).

## Testing

`BaseTests` grows with the rules. The gameplay must not leak into the world's generation:
the frozen hashes of the worlds, backstories, chronicles and legends stay the same. The
stories the base tells are deterministic from the seed and the play.
