# The Feud of Osulf — a human variant

A human variant of [the first playable](base-game-first-scenario.md): the same premise — an
avenger, a vow, a hard choice — but the human's **short life** makes the blood feud outlive the
individual, and the choice is whether to **pass it on or end it for the next generation**. The
people are real, generated in seed 22's world: Osulf, Adaburga, Walred, Randfred. It shares
[the plan](base-game-plan.md)'s interaction model; this doc spells out what the human race
changes.

## The scenario

### The people (real, from seed 22)

- **Randric** — a trader, Adaburga's spouse, slain by Etheleva (186).
- **Adaburga** — your parent (war 87, cruel 31): avenged Randric by slaying Etheleva in a duel
  (191); then **murdered by Walred** (206).
- **Walred** — the murderer (war 100, cruel 100, ambition 90): slew Adaburga by treachery after
  losing a duel; later goes **mad** and becomes a killer.
- **Osulf** — you: a farmer (war 58, **cruel 16**, **ambition 16**), Adaburga's child; gentle
  and unambitious. You have a newborn child, **Randfred** (born 218).

### The wound — inherited

The feud is older than you: Etheleva killed Randric; your parent Adaburga avenged (a duel);
Walred avenged Etheleva by **murdering** Adaburga (treachery). You swear to avenge your parent
(211). The vow is **passed down** — humans die young, and the feud outlives them.

### The hard truth — the feud is bigger than you

Walred is war 100, cruel 100; you (war 58) cannot beat him honorably, and he already resorted to
murder. Pursuing the feud likely means your death — **and your child Randfred inherits it.** The
feud escalates (duel → murder → madness); each generation pays.

### The lever

Walred's treachery (murder after a lost duel) and his madness are crimes that could unravel him
— but he is war 100, and the feud corrupts whoever pursues it. The lever is real but costly.
**Real lever:** the murder and the madness are in the generated history.

### The human means

- **The farm and the family** — your farming upbringing; the land, the kin, the child.
- **The next generation** — Randfred is the reason to end it.
- **The choice to break the cycle** — let go, so your child does not inherit the feud.

### The arc

The human dilemma: **keep the feud** (avenge your parent, but likely die, and your child inherits
it) or **let it go** (end the cycle; your child grows up free). In the fixed chronicle Osulf lets
go (219, `event.vow_left`, variant **"child"**) for the newborn Randfred — ending the feud. Walred
goes mad and dies a killer.

### The endings

- **Keep the feud, avenge** — likely die; the child inherits it.
- **Expose Walred's treachery / madness** — the lever, costly.
- **Let it go for the child** — the chronicle's Osulf; the cycle broken.
- **Pass it on** — the child inherits the feud; the cycle continues.

Each ending is told as your tale through the Legends.

## How the player plays (what the human changes)

The interaction model is [the orc scenario](base-game-first-scenario.md)'s — the view of your
people, scarce actions per step, crossroads as cards, the telling as feedback, the world that
does not wait. The human race adds:

- **The inherited feud** — the vow is passed down; the feud is bigger than one short life.
- **The child / the next generation** — a visible reason to end it; your choices shape what the
  child inherits.
- **The verbs lean to family and the farm** — Farm, Raise the child, Visit kin, Shelter,
  alongside the relational verbs (Reveal, Judge, Arrange) and Strike.

### A worked turn (Osulf, year 218)

- **State:** your parent Adaburga murdered by Walred; you swore the vow. Your child Randfred just
  born. Walred is war 100 and cruel — you cannot beat him. Two actions this season.
- **You could:** Strike (hopeless, war 58 vs 100); Expose Walred's treachery (the lever); Raise
  the child (the next generation); Let go.
- **You Raise the child / Let go** → the feud ends; Randfred grows up free of it.
- **The world advances:** Walred goes mad; the feud would have consumed another generation.
- **The game tells you:** "The vow is laid down; Randfred will not inherit it; Walred rages on,
  but the cycle is broken."
- The crisis was not whether you could win, but whether the feud should continue through you.

## The race contrast

- **Orc Gargra** — outmatched, *lets the vow go*: a choice of will, for himself.
- **Dwarf Durstein** — outmatched, *killed by the house curse*: a doom beyond his will.
- **Elf Ceriel** — capable, *waits until time cheats her*: a tragedy of patience and longevity.
- **Human Osulf** — the inherited feud, *lets it go for the child*: a choice for the next
  generation, breaking the cycle.

Same premise; the race changes the means, the flavor and the tragedy. That is the replayability
— another seed and race give another Gargra.

## Mapping and freeze-safe

- The same mapping as the orc scenario: the verbs → slice 2's interpersonal rules; the
  crossroads → the `HandOfFate` nudge shape; the vow progress and endings → slice 3's goals; the
  telling → the Legends; the people → slice 1 (read from the world).
- The feud reuses the chronicle's vow / rivalry machinery; Walred's madness reuses ascension /
  cultivation; the "child" `vow_left` reuses `Vows`. The short life is the human race's own span.
- All game-local; reads the world; writes nothing into the chronicle. The frozen hashes stay the
  same; `BaseTests` grows. The same seed and play give the same Osulf and the same tale.
