# The first playable (a vertical slice)

The first buildable game, carved out of [the plan](base-game-plan.md)'s vision. **One
scenario, one building loop, one crossroads** — playable from start to ending, proving the
core. Everything else is *vision*, explicitly deferred. This is the answer to "what do we
build first," not "what is the whole game."

## The goal

Prove the core loop end-to-end: **you are a person, building pursues your story, the world
does not wait, and the game tells your tale.** A vertical slice, not the whole game. If this
works, the vision is worth building; if it doesn't, we learn cheaply.

## What is in (the minimal core)

- **One scenario: Gargra** (the orc, [the first scenario](base-game-first-scenario.md)). You
  play Gargra — brave, not cruel, no warrior — who swore to avenge Ograk against the usurper
  Sharok and cannot win by force.
- **A small community** — a handful of figures (Gargra, Sharok, the ally who concealed the
  crime, the refugees, the pilgrim who knows the secret), kept as a **schema-valid
  mini-world** (the [spikes](base-game-community-drama.md)' requirement). Largely **scripted
  beats with light rules**, not a full mini-chronicle.
- **One building loop** — shelter the refugees (house), a farm (food), a hall (allies), a
  shrine (draws the pilgrim who knows Sharok's secret — the lever). Building pursues the vow.
- **One crossroads** — the reveal / keep / let-go crisis. The single hard choice.
- **The world as weather** — a few news events (Sharok consolidates, a lean year, a raid
  threat) press on the community.
- **Scarce actions per step; the world advances** whether you act or not.
- **The telling** — the Legends tell Gargra's tale at the end (proven by the spikes).

## What is out (the vision, deferred)

- **The full CK3 scheme layer** (murder / blackmail / fabricate as a system) — the first
  playable has the one crossroads, not a scheme engine. See [the CK3 variant](base-game-ck3.md).
- **The dynasty arc** (play across generations, the heir).
- **The ruler role / full base management** (needs / skills / health — the RimWorld layer).
- **Other races / scenarios** (dwarf, elf, human) — orc first.
- **The full community mini-chronicle** — the first playable's community is scripted beats
  with light rules; the full simulation ([slice 2](base-game-community-drama.md)) comes later.
- **The full building set** — only the loop's four buildings.

## The build order

1. The community as a schema-valid mini-world (the spikes' scaffolding) + Gargra's figures.
2. The building loop (shelter / farm / hall / shrine), emitting events **to the Legends'
   contracts**.
3. The world-as-weather (a few news events) + scarce actions + the step loop.
4. The crossroads (reveal / keep / let-go).
5. The telling (reuse `TaleFinder` / `LegendBook`) + the ending.

## Done means

- Playable start to ending as Gargra.
- Building pursues the vow (the shrine draws the pilgrim = the lever).
- The crossroads forces the reveal / keep / let-go choice.
- The game tells a **clean tale** at the end (no raw keys or placeholders — the spikes' leak
  check).
- Deterministic: the same seed and play give the same tale.
- The frozen world hashes are unchanged.

## Why this slice

- Proves the core (character-first, building-as-story-engine, the telling) **end-to-end**.
- Reuses the **proven telling** (the spikes) and the real event vocabulary — no new telling
  code.
- **Bounded scope:** a scripted community + one loop + one crossroads, not the full sim.
- **Contains the risk:** correct event emission is needed for only a handful of events, not a
  full mini-chronicle. The hard part of slice 2 is deferred until the core is proven.

## The path after

Once the core is proven: the full community simulation (slice 2), more scenarios and races,
the CK3 scheme layer, the dynasty arc — the vision, built on a proven core. The first
playable is the foundation, not the cathedral.

## Freeze-safe

`Game.Base`'s own data and simulation; reads the world; writes nothing into the chronicle.
The frozen hashes stay the same; `BaseTests` grows. The same seed and play give the same
Gargra and the same tale.
