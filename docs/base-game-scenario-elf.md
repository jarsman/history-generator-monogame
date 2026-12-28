# The Vow of Ceriel — an elf variant

An elf variant of [the first playable](base-game-first-scenario.md): the same premise — an
avenger, a vow, a hard choice — but the elf's **long life** changes the tragedy. The people are
real, generated in seed 21's world: Ceriel, Ithan, Steindis. It shares
[the plan](base-game-plan.md)'s interaction model; this doc spells out what the elf race
changes.

## The scenario

### The people (real, from seed 21)

- **Ithan** — the slain, killed **as a guest** (guest-right violated).
- **Steindis** — the dwarf who slew him: a deep-farmer and ruler (skill_rule 97), war 30;
  dies of **old age** at 102.
- **Ceriel** — you: a hunter elf (flint_knapper, hunting upbringing), **capable** (skill_war
  79) and **cruel** (91), but of **low ambition** (6); you live **153 years** (81–234).

### The wound

Year 178: Steindis slays Ithan as a guest (`event.guest_slain` — a treacherous violation of
guest-right). You swear vengeance (the chronicle's `event.vow`, `goal.avenge`).

### The hard truth — the elf's patience

Unlike Gargra (outmatched) or Durstein (cursed), you **can** take vengeance — war 79, cruel 91.
But you are an elf: you can wait, and you do. You wait **44 years**. And the dwarf Steindis dies
of **old age** in 222, before you act. The vow is **lost** (`event.vow_lost`), cheated by time
and your own patience. You live on 12 more years with the unavenged dead.

### The lever

The guest-slaying is a grave crime against guest-right. Exposing Steindis's treachery could
unravel him (the secret lever) — but you waited, and he died of old age. **The lever expired
with the target.** That is the elf's trap: the long view lets the chance slip away. **Real
lever:** the guest-slaying (`event.guest_slain`) is in the generated history.

### The elf means

- **The hunt and the forest** — your hunting upbringing; you track, you wait, you outlast.
- **Patience as strength and trap** — you can outwait anyone, but the shorter-lived die first.
- **The vow's price grows over the decades** (`event.vow_price`, year 180) — you live with it a
  long time.

### The arc

The elf dilemma: **act now** (against your patient nature) or **wait** (and lose the target to
time). The vow's price grows; the target ages; the chance slips. In the fixed chronicle you
wait, and time cheats you.

### The endings

- **Act swiftly** — take the vengeance you are capable of, against your nature.
- **Expose the guest-slaying** — unravel Steindis with the lever, before it expires.
- **Wait, and the target dies of old age** — the chronicle's Ceriel; the vow lost to time.
- **Let the vow go** — live the long life with the unavenged dead.

Each ending is told as your tale through the Legends.

## How the player plays (what the elf changes)

The interaction model is [the orc scenario](base-game-first-scenario.md)'s — the view of your
people, scarce actions per step, crossroads as cards, the telling as feedback, the world that
does not wait. The elf race adds:

- **The long view** — time is your weapon and your trap. You can wait, but the shorter-lived
  target ages and dies; waiting is a real choice with a real cost.
- **The vow's price grows over decades**, not years.
- **The verbs lean to the hunt and patience** — Hunt, Track, and **Wait** (the elf's defining
  choice), alongside the relational verbs (Visit, Shelter, Reveal, Judge, Arrange) and Strike.

### A worked turn (Ceriel, year 178)

- **State:** Ithan just slain as a guest; you swore the vow. You are capable (war 79) and cruel
  (91) — you could end this now. Two actions this season.
- **You could:** Strike now (you can win); Expose the guest-slaying (the lever); Hunt / bide
  your time (the elf way); Wait.
- **You Wait** → the years pass; the vow's price grows; Steindis ages and consolidates.
- **The world advances:** a decade slips; the target grows old.
- **The game tells you:** "The vow eats at you; Steindis is grey now; the guest-slaying is
  still unpunished; you have time — perhaps too much."
- The crisis approaches: act before the target dies of old age, or let time decide.

## The race contrast

- **Orc Gargra** — outmatched, *lets the vow go*: a choice of will.
- **Dwarf Durstein** — outmatched, *killed by the house curse*: a doom beyond his will.
- **Elf Ceriel** — capable and cruel, but *waits 44 years* until the target dies of old age: a
  tragedy of her own patience and longevity.

Same premise; the race changes the means, the flavor and the tragedy. That is the replayability
— another seed and race give another Gargra.

## Mapping and freeze-safe

- The same mapping as the orc scenario: the verbs → slice 2's interpersonal rules; the
  crossroads → the `HandOfFate` nudge shape; the vow progress and endings → slice 3's goals; the
  telling → the Legends; the people → slice 1 (read from the world).
- The guest-slaying reuses the chronicle's guest-right / custom machinery (`event.guest_slain`);
  the vow's price reuses `Vows`. The long life is the elf race's own span.
- All game-local; reads the world; writes nothing into the chronicle. The frozen hashes stay the
  same; `BaseTests` grows. The same seed and play give the same Ceriel and the same tale.
