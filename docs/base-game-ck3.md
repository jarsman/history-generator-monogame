# The base game, CK3-style (a design variant)

Crusader Kings 3 is the closest reference to this repo: **character-first**, where the game
*is* the interpersonal drama — murders, betrayals, marriages, secrets, hooks. This variant
keeps the community/base scale but adds CK3's **interactive intrigue** (schemes, hooks,
secrets) and the **dynasty arc**. It is an evolution of [the plan](base-game-plan.md), not a
replacement — the current scenarios are already CK3-style character drama.

## Why CK3, not RimWorld

RimWorld is *simulation-first* (needs/skills/health, indirect control). CK3 is
*character-first*: you play a person, then their heir, and the game is their stories. That is
the current design's philosophy ("be a person, stories between individuals"). The generator
is nearly a **CK3 history engine already**.

## The generator already has CK3's substance

The striking part — CK3's intrigue mechanics map onto systems the generator **already has**:

| CK3 | The generator has |
|---|---|
| Personality / education traits | the 9 traits (ambition, bravery, cruelty, greed, piety, …) |
| Skills (diplomacy/martial/stewardship/intrigue/learning) | `skill_rule` / `skill_war` / `skill_craft` / `skill_lore` + the 45 occupations |
| Friends / rivals / lovers / family | `figure_link` (friend, rival, spouse, parent, child) |
| **Secrets** (murders, thefts, lies) | `Secrets.cs` — `Deed.Murder/Theft/Lie`, `HasProof`, `Knower`, `Blamed` |
| **Hooks** (leverage / blackmail) | `event.blackmail` (variants **silver / office / seat**) + `blackmail_ended` |
| **Schemes** (plots) | `event.plot_formed` / `plot_discovered` (Ambitions) |
| Opinions / vassals | `figure_link` + `entity_relation` (standing) |
| Stress (acting against nature) | derivable from traits (a gentle character doing a cruel act) |
| Dynasty / legacy | `dynasty` + the multi-generational feud (the Osulf variant) |

The Legends already tell **schemers and blackmailers** (`tale.kind_schemer`,
`tale.kind_blackmailer`). So the substance is there; what is missing is the *player-driven*
intrigue layer.

## What this variant adds

1. **The interactive intrigue layer** — the player runs **schemes** (the plan's nudges,
   formalized): murder, blackmail, marry, sway, fabricate. Each is a scheme with a target, a
   chance, a cost and a consequence, emitting the existing events.
2. **The dynasty arc** — play a character; on death, play the heir; the feud/legacy spans
   generations (the Osulf variant already hints at this).
3. **The ruler role** — a local lord managing a holding (the base: hall/shrine/farm/wall)
   *and* their personal life and dynasty.

## The schemes (player mechanics)

Formalize the nudges into CK3-style schemes, each emitting the existing event vocabulary so
the Legends tell the result:

- **Murder** → `plot_formed` → success: `murdered` (a secret, with proof/knower/blame);
  failure: `plot_discovered`, `murder_failed`.
- **Blackmail (a hook)** → `secret_learned` gives the hook → `blackmail.silver` /
  `blackmail.office` / `blackmail.seat`; the target complies, or it ends (`blackmail_ended`).
- **Marry / seduce** → `married`, the relationship (and its consequences).
- **Sway** → `befriended`, an opinion shift.
- **Fabricate** → a false secret (the `Lie` deed), to hook or ruin someone.

Each scheme: a **target**, a **chance** (from skills/traits/opinion), a **cost**, a **risk**
(discovery), and a **consequence**. The generator's events tell what happened; the player
chose it.

## The dynasty arc

- You play a character; on death you play the **heir** — the dynasty continues.
- The feud/legacy spans generations: keep it or end it for the child (the Osulf choice).
- The dynasty's renown is the long arc; the individual lives are the chapters.

## Keeping the community/base scale

This is **CK3 zoomed into one holding**, not a whole realm:

- You are a **local lord** (a village head, a minor lord), not a king. The base-building
  (hall/shrine/farm/wall) is your holding; the characters are your community.
- The world beyond is the **weather** (the chronicle's news), as in the plan.
- This keeps the scope bounded (one community) while adding CK3's character depth — the
  best of both, without a grand-strategy's scale.

## The unique value

CK3's characters are generated but relatively shallow. **This generator's characters are
deep** — real histories, vows and secrets that play out over years. A CK3-style game with
*these* characters has richer emergent drama than CK3 itself, and the generator already
produces the substance.

## Relation to the existing design

- An **evolution, not a replacement**. The scenarios (Gargra, Durstein, Ceriel, Osulf) are
  already CK3-style drama; the building set, interaction model and telling all carry over.
- The scheme/hook layer **formalizes the nudges**; the dynasty arc **extends the human feud**.
- The reuse-spike findings still apply: the community is a schema-valid mini-world, and the
  scheme events must be emitted to the Legends' contracts.

## Freeze-safe and versioning

- `Game.Base`'s own simulation and data; reads the world; writes nothing into the chronicle.
  Its own `RulesVersion`. The frozen hashes stay the same; `BaseTests` grows.
- The schemes reuse the existing event vocabulary (`plot_*`, `secret_*`, `blackmail*`), so
  the Legends tell them with no new telling code.

## Steps

1. The scheme/hook layer: formalize the nudges into schemes using the `plot` / `secret` /
   `blackmail` events.
2. The dynasty arc: play across generations; the heir; the feud/legacy.
3. The ruler role: the holding (base-building) plus the personal life and dynasty.
