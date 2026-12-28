# People and their tales (base game, slice 1)

The foundation: people the base from the world's figures, and surface who they are and what
they have lived. This details slice 1 of [the base-game plan](base-game-plan.md). It is pure
reading of the world package — freeze-safe, no simulation yet (that is
[slice 2](base-game-community-drama.md)).

## The key idea

The world already has its people, fully lived: character, kin, friends, rivals, offices,
goals, vows, secrets, and a tale for the dramatic ones. The Legends already tell each
person's page (`LegendPages.TellFigure`) and portrait. Slice 1 gathers these individuals to
the base and lets the player meet them and learn their dramas — reusing the whole per-person
machinery, reading the world's `Facts`.

## Who comes to the base

- **By place** — figures are located by `home_site_id` (the person page already turns this
  into a cell). Those whose home site is within reach of the base's cell are near.
- **The displaced above all** — the exiled, the fled, the recluse (the figure's state and
  events: an exile, a flight, a disgrace). Those with no home are the ones who come to a new
  place, each for a reason the chronicle already knows.
- **The notable** — the rulers and office-holders of the nearby realms (`Explore` already
  names the realms), and the dramatic lives `TaleFinder` scores high: usurpers, avengers,
  vow-keepers, the ascended.
- The selection is `Game.Base`'s own, deterministic from the seed and the site: who is near,
  who is displaced, who is worth meeting. It reads the world; it changes nothing.

## What the player learns of each

Reuse the per-person page (`LegendPages.TellFigure`) and the Legends:

- Name, race and epithet, born, home, died or left, and how they live now (`LifeOf`).
- Character (the traits), skills, upbringing, work, and the portrait — look, habit, speech,
  keepsake (`LegendBook.Portraits`).
- Family, offices held, bonds (friend, rival, master, disciple), relics.
- Their goal, vow and secret; and their tale, if they have one (`TaleFinder` + `LegendBook.Tell`).
- Where they are (`home_site_id` → cell), so the player sees who is near the base.

## The meeting

- The player meets individuals: opens their page, reads their life and ties, follows their tale.
- The base's roster is who has gathered; the player sees their relationships to one another
  (`Ties`) and to the place.
- This is meeting and learning, not yet turning stories. Slice 1 reads; slice 2 nudges.

## The base state in slice 1

- The site, the roster of gathered people (ids into the world's figures), and links to their
  world stories.
- No simulation yet: the people are the world's, their stories the world's frozen history.
  The base holds a roster, not a new history.

## Reuse and new work

- **Reuse:** `LegendPages.TellFigure` (the person page), `LegendBook.Portraits`,
  `TaleFinder` / `FindTales` / `Tell`, `Ties`, `Facts` — all reading the world's tables.
- **New:** the selection (who is near, displaced, notable), the roster, the meeting
  interaction, and tying people to the base's place.
- The per-person machinery already exists (the viewer uses it); slice 1 points it at the
  base's gathered people.

## Freeze-safe

- Pure reading of the world package. No world event, no chronicle change. The frozen hashes of
  the worlds, backstories, chronicles and legends stay the same; `BaseTests` grows.
- The roster and selection live in `Game.Base`, not in `data/defs`.

## Steps within the slice

1. Locate the world's figures by `home_site_id`; find who is near the base and who is displaced.
2. The selection: gather a roster of the near, the displaced and the notable (deterministic).
3. Surface each: reuse `TellFigure`, the portrait and the tale; the meeting interaction.
4. Show ties among the gathered and to the place; the player follows stories.

## Testing

- Deterministic: the same seed and site give the same roster.
- The frozen world hashes are unchanged.
- Each gathered person's page tells cleanly in all three languages (reuse the existing
  person-page tests).
