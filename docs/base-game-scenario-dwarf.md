# The Vow of Durstein — a dwarf variant

A dwarf variant of [the first playable](base-game-first-scenario.md): the same premise — an
outmatched avenger, a vow, a hard choice — but another race changes the *means*, the *flavor*
and the *tragedy*. The people are real, generated in seed 21's world: Durstein, Arnmar,
Brigid. It shares [the plan](base-game-plan.md)'s interaction model; this doc spells out what
the dwarf race changes.

## The scenario

### The people (real, from seed 21)

- **Arnmar** — a master mason (skill_craft 100), **Durstein's father**, slain in a duel.
- **Brigid** — the human who slew him: pious (100), learned (skill_lore 100), capable
  (skill_war 68). She later dies by **tribulation**, walking the path of ascension.
- **Durstein** — you: a **deep-mushroom farmer** and crafter (skill_craft 65), *gentler* than
  Gargra (cruelty 3) but **greed 100**, and a hopeless warrior (**skill_war 8**).

### The wound

Year 31: Brigid slays your father Arnmar in a duel. Over the body you swear vengeance (the
chronicle's `event.vow`, `goal.avenge`).

### The hard truth — doubly dwarf

You cannot fight (war 8 vs 68), so the vow must be worked through *craft and building* — the
dwarf way — or abandoned. And there is a second burden Gargra never had: **your house is under
a curse.** In the fixed chronicle the curse kills you (`event.curse_death`, "hunt") in year 33,
just two years after the vow, before you can act. The vow dies with you, unkept.

### The dwarf means

- **The deep farm** feeds you — mushrooms in the deep, hardy against drought.
- **The smithy / workshop** — your craft (65) could forge a relic to break the curse, a weapon
  you cannot wield, or a masterwork to trade for leverage.
- **Building pursues the vow** (as in the plan): shelter, hall, shrine — but through craft, not
  war.
- **Greed (100)** complicates it: spend your craft on vengeance, or on profit?

### The lever

Was the duel honorable, or treachery? Learning Brigid's hidden crime could unravel her (the
secret, as a gameplay lever — the duel was open in the chronicle, so the secret is a play
possibility). But the **curse** is the real dwarf doom hanging over every choice. **Designed
lever** (the treachery-secret); the curse is real.

### The arc

Two burdens at once: **avenge your father** and **lift the house curse** before it takes you.
The vow's price grows and the curse stirs; Brigid consolidates and walks the path. The chance
slips if you wait — and the curse may take you first.

### The endings

- **Avenge and break the curse** — both burdens lifted.
- **Avenge, but be taken by the curse** — the vow kept, the doom paid.
- **Lift the curse, but let the vengeance go** — live, with the unavenged dead.
- **Die with both unfulfilled** — the chronicle's Durstein.

Brigid's own tribulation death is a kind of distant justice. Each ending is told as your tale
through the Legends.

## How the player plays (what the dwarf changes)

The interaction model is [the orc scenario](base-game-first-scenario.md)'s — the view of your
people, scarce actions per step, crossroads as cards, the telling as feedback, the world that
does not wait. The dwarf race adds:

- **The curse is a ticking doom** — a visible burden on your house that may take you; lifting
  it is a goal alongside the vow (the curse-breaker's path).
- **Greed is a temptation** — actions that profit versus actions that avenge; the dwarf flaw
  pulls at the vow.
- **The verbs lean to craft and building** — Build (smithy, deep farm, hall, shrine), Forge (a
  relic, a masterwork), alongside the relational verbs (Visit, Shelter, Reveal, Judge, Arrange).

### A worked turn (Durstein, year 31)

- **State:** your father just slain in a duel; you swore the vow. The house curse hangs over
  you. Two actions this season.
- **You could:** Forge toward a curse-breaking relic (slow, costly); Visit the ally who knows
  the duel's truth (the secret); Work the deep farm (food, and profit — greed whispers); Wait.
- **You Forge** → progress toward the relic, but the curse stirs; the masterwork could be sold
  for gain instead of spent on the curse.
- **The world advances:** Brigid consolidates; the curse tightens.
- **The game tells you:** "The relic takes shape; the curse is nearer; your greed counts the
  masterwork's price; Brigid's grip tightens."
- The crisis approaches: avenge, lift the curse, or let go — before the curse decides for you.

## The race contrast

- **Orc Gargra** — warrior culture, brave, *lets the vow go*: a choice of will.
- **Dwarf Durstein** — craft culture, gentle but greedy, *killed by the house curse*: a doom
  beyond his will. The means are craft, building and the deep farm; the curse and greed are
  dwarf burdens Gargra never faced.

Same premise; different means, flavor and tragedy. That is the replayability — another seed
and race give another Gargra.

## Mapping and freeze-safe

- The same mapping as the orc scenario: the verbs → slice 2's interpersonal rules; the
  crossroads → the `HandOfFate` nudge shape; the vow/curse progress and endings → slice 3's
  goals; the telling → the Legends; the people → slice 1 (read from the world).
- The curse reuses the chronicle's old-oath curse machinery; Brigid's tribulation reuses
  ascension. The deep farm reuses `livelihood.deep_farming` and the mushroom_grower.
- All game-local; reads the world; writes nothing into the chronicle. The frozen hashes stay
  the same; `BaseTests` grows. The same seed and play give the same Durstein and the same tale.
