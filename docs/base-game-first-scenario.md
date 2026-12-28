# The Vow of Gargra — a first playable

A concrete first playable for the base game: one character, one vow, one secret, one hard
choice — and the building that makes them possible. The people are real, generated in seed
105's world: Gargra, Ograk, Sharok. It builds on [the plan](base-game-plan.md)'s slices; the
interaction borrows Fate's crossroads-and-cards shape but puts the player *inside* the story,
and building is how the vow is pursued.

## The scenario

### The people (real, from seed 105)

- **Ograk** — a capable ruler (skill_rule 96, skill_war 96), usurped and slain.
- **Sharok** — the usurper: cruel (82), pious (95), a great warrior (83), ambitious (97).
- **Gargra** — you: brave and ambitious (100, 100) but **not cruel** (13) and **no warrior**
  (skill_war 38).

### The wound

Year 5: Sharok usurps and slays Ograk. Over the body you swear vengeance (the chronicle's
`event.vow`, `goal.avenge`).

### The hard truth

You cannot beat Sharok. Direct vengeance is death. The vow must be worked through *people and
building* — or abandoned. In the fixed chronicle Gargra let it go in year 9 (`event.vow_left`);
your play may differ.

### The lever

You learn Sharok's claim rests on a hidden crime — a murder none saw through. The proof could
unravel him, but it implicates the ally who concealed it. (The `Secrets` machinery: proof goes
hand to hand, and silence costs.) **Designed lever:** Sharok's hidden crime is not in the
generated history (Ograk died by open usurpation); the characters and the vow are real.

### The vow, built

Gargra cannot fight, so he builds the community that can challenge Sharok:

- **Shelter** the refugees Sharok's cruelty drives out → they owe you their loyalty and the
  community grows. But they need houses and food, and both cost labor and land.
- **A farm** to feed them → food, and the harvest feasts (the first furrow makes friends, the
  last sheaf can quarrel) where the community bonds. A **granary** stores the harvest against
  the lean year Sharok causes.
- **Raise a hall** → feasts where the wronged gather and alliances against Sharok are made
  (or where a spy slips in).
- **Build a shrine** → it draws pilgrims, and among them one who knows Sharok's hidden crime.
  The lever arrives *through* building.
- **A wall** against Sharok's raid.

Each building is commissioned from a person (their skill, their loyalty), paid in materials
and labor and social goodwill, and takes time while the world advances. Building is not beside
the vow; it is how the vow is worked.

### The arc

The vow's price grows — it eats your years and peace. Sharok consolidates; allies die or
defect; the chance slips if you wait; the secret can be learned by others. Toward the crisis a
crossroads forces the choice.

### The endings

- **Reveal** → Sharok falls, the vow kept, the ally ruined — you betrayed them.
- **Keep** → the ally safe, Sharok stands, the vow waits or is lost.
- **Let go** → peace and the ally kept, the unavenged dead lived with.

Each is told as your tale through the Legends.

## How the player plays

### The view

You see yourself and your community, not a spreadsheet:

- Your people, each with their tie to you (friend, rival, kin, owes-you / you-owe) and state.
- Your vow (its progress and price), the secret(s) you hold, your standing.
- Your buildings and what they enable; the world's news — what happens beyond.
- The map (the base and its neighbours), as the base screen already has.

### Time and scarcity

- Time advances in steps (a season or a year). You have **a few actions per step** — you are
  one person and cannot do everything. Scarcity is what makes choice meaningful.
- Then the world advances and responds, whether you acted or not. **The world does not wait.**

### The verbs

Each step, spend your actions:

- **Visit / Talk** — tend a relationship, learn news or a secret, persuade.
- **Shelter** — take someone in: gain loyalty, anger their enemies.
- **Build** — commission a person to raise a house, farm, hall, granary, wall, shrine or
  workshop: it costs materials, their labor and social goodwill, takes time, and enables the
  next drama (a hall for feasts, a shrine for pilgrims, a farm for food and the harvest, a
  granary for the lean-year choice). Building is how you pursue the vow.
- **Reveal / Keep** — tell a secret to whom you choose, or hold it.
- **Swear / Keep / Let go** — your vow.
- **Judge** — punish or forgive a wrong.
- **Arrange** — a marriage, an alliance.
- **Strike** — attempt the vengeance (risky; you are outmatched).

Each acts on a person or thing and shifts the web — the relationships, the secret, the vow.

### Crossroads

At the dramatic beats a crossroads interrupts, as Fate's does: a few cards, each a choice, and
a "let be." The reveal / keep / let-go crisis is one. You pick a card and confirm; the story
turns. It is Fate's `ChoiceCard` / let-be / confirm shape, but the cards are relational.

### Feedback

After each step the game tells you what changed, in prose, through the Legends: the relationship
that shifted, the secret that moved, the vow's price, the building that rose, the world's news.
You read the consequence, not a number.

### The loop

1. Read the state — your people, vow, secret, buildings, news.
2. Spend your actions (or wait).
3. A crossroads may force a hard choice.
4. The world advances a step and responds.
5. The game tells you what changed.
6. Repeat until an ending; the game tells your tale.

### A worked turn (Gargra, year 5)

- **State:** you just swore the vow. Sharok rules. Refugees from his cruelty are at the
  border. Two actions this season.
- **You could:** Shelter the refugees (loyalty, but they need houses and food); Break ground
  for a farm (food, but it yields only after a season); Visit the ally who concealed Sharok's
  crime (learn the secret); Visit a wronged neighbour (alliance); Wait.
- **You Shelter the refugees and commission a house** → they owe you; the carpenter's labor
  is spent; the neighbour whose land you built on grudges.
- **The world advances:** Sharok consolidates; a neighbour defects.
- **The game tells you:** "The refugees are housed and loyal, but hungry — the farm must
  follow; the carpenter is weary; the neighbour you built against is cold; Sharok's grip
  tightens."
- The lever and the crisis approach: the shrine will draw the one who knows the secret; then
  reveal, keep, or let go.

## Mapping to the rules

- The verbs → [slice 2](base-game-community-drama.md)'s interpersonal rules.
- Building → the plan's story-engine and slice 2's rules (the occupations as builders,
  `cell_resource` as materials, the place-pages as a building's history).
- The crossroads → the nudge shape (`HandOfFate`'s `Find` / `IsPossible` / `Push`), relational.
- The vow/secret progress and endings → [slice 3](base-game-goals-and-endings.md)'s goals
  (`ProgressOf` / `EffectOf` / `Ending`).
- The telling → the Legends (`Facts` / `TaleFinder` / `LegendBook`).
- The people → [slice 1](base-game-people-and-tales.md) (read from the world; here Gargra, Ograk
  and Sharok are real).

## Why this interaction works

- **Scarcity** (few actions) → every choice costs something.
- **The world does not wait** → urgency, tragedy; you can miss things.
- **Building is the means** → you pursue the vow by raising the community, not by fighting.
- **The telling** → you read consequences, and the payoff is your story.
- **Be a person** → the stakes are yours.

## Freeze-safe and scope

- All game-local; reads the world; writes nothing into the chronicle. The frozen hashes stay the
  same; `BaseTests` grows.
- One character, one vow, one secret, one crossroads — the smallest playable that demonstrates
  every mechanic. Replayable: another seed gives another Gargra.
