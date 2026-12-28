# Goals and endings (base game, slice 3)

What the play is for: goals tied to the stories, the world's pressures, and buildings as the
stage. This details slice 3 of [the base-game plan](base-game-plan.md), building on
[slice 1](base-game-people-and-tales.md) (the people) and [slice 2](base-game-community-drama.md)
(the drama and the nudges). It is `Game.Base`'s own version; freeze-safe.

## Goals tied to stories

Fate's destinies are of realms — one crown, mortal heaven, long silence. The base's goals are
personal, of the people:

- a vow fulfilled, a feud ended, a wrong avenged, a secret brought to light, a line raised,
  a community that endures.
- The player aims at a story outcome, often tied to a particular person: see Aldric keep his
  vow, reconcile two houses, bring a hidden murder to light, raise a child to a throne.

It mirrors Fate's model, on the community instead of the world:

- `ProgressOf(goal, community)` — 0 when far, 1000 when come true, worked out from the
  community tables (the vow kept, the feud's end, the line's rise).
- `EffectOf(nudge, goal)` — whether a relational nudge (slice 2) brings the goal nearer, leads
  away, or does neither. The aim shapes which nudges matter, as `Aim` does in Fate.

## Endings

- A goal comes true (progress 1000) → its ending, told as a tale.
- The community endures to a horizon → an ending: a community that lived (the base's answer to
  Fate's Unwritten Age).
- Failure: the community disperses or is extinguished → an ending.
- Each ending is told through the Legends, as Fate tells its endings.

## The world's pressures

The world's news — which `BaseGame.Advance` already gathers as `News` and `Changes` — presses
on the community and turns its stories:

- a war takes a son (a death, then a vengeance);
- a fallen realm sends refugees (arrivals, slice 1);
- a lean year forces a choice;
- a beast threatens the fold.

These are inputs to the drama (slice 2's simulation answers them); the world is the weather,
the people are the story. The lean year mirrors the chronicle's `Hunger` dilemma — open the
granaries, shut them, ask a neighbour, or take by force — an interpersonal choice with
consequences the community remembers.

## Buildings as the stage

Buildings are game-local state that shapes how the drama resolves, not the focus:

- a granary in a lean year → the choice (open, shut, ask, take);
- a wall → a raid defended or not;
- a shrine → a pilgrim arrives, a new person with a story;
- a hall → a feast, where people befriend, make peace, or quarrel.

They follow the land (the world's resources, `CellAt` / `cell_resource`) and the community's
needs. They serve the stories, not the other way round. They are `Game.Base`'s own data,
deterministic, not in `data/defs`.

## Reuse and new work

- **Reuse:** Fate's destiny model (`ProgressOf` / `EffectOf` / `Ending`), the `News` / `Changes`
  mechanism, the `Hunger` dilemma's shape, and the Legends for telling endings.
- **New:** the personal story-goals (instantiated from the community), the endings, the wiring
  of the world's pressures into the drama, and the buildings-as-stage rules.

## Freeze-safe

- All game-local; reads the world's news; writes nothing into the chronicle. The frozen hashes
  of the worlds, backstories, chronicles and legends stay the same; `BaseTests` grows.
- Buildings and goals live in `Game.Base`'s own data, not in `data/defs`.

## Steps within the slice

1. Story-goals: the personal aims; `ProgressOf` from the community tables; `EffectOf` for the
   relational nudges.
2. Endings: goal-true, endurance, failure; tell them through the Legends.
3. World pressures: wire the `News` into the drama (war, refugees, lean year, beast).
4. Buildings as the stage: the granary choice, the wall, the shrine, the hall — shaping how
   events resolve.

## Testing

- Deterministic: the same seed and play give the same progress and the same endings.
- The frozen world hashes are unchanged.
- Endings tell cleanly in all three languages.
- A simulated player (as Fate's `SimulatedPlayer`) can aim at a goal and reach endings — a
  balance check, as `historygen fate` is for the idle game.
