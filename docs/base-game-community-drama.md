# The community drama (base game, slice 2)

The heart of the base game: the stories between the individuals of the base. This details
slice 2 of [the base-game plan](base-game-plan.md). It is `Game.Base`'s own simulation, with
a version of its own; it reads the world but writes nothing into the chronicle.

## The key idea

The Legends and Tales do not read objects — they read **tables** (`figure`, `event`,
`event_participant`, `figure_link`, and the rest). So the base's community is kept as a
small set of those same tables. The drama fills them; the Legends then tell the base's
people as they tell the world's. Two spikes proved this works — and showed it is not quite
"free": the community must be a **schema-valid mini-world**, and events must be **emitted to
the Legends' contracts** (see below). The community is a little history beside the world's,
in the same shape, and never written into it.

## What the spikes proved

Two throwaway spikes built a small from-scratch community as the world's tables and ran the
real `TaleFinder` / `LegendBook` on it.

- **The reuse holds.** A handful of figures and interpersonal events, told by the existing
  machinery, produced a coherent tale ("Aldric, Who Kept the Vow") with a portrait, cast and
  character — no new telling code. The premise is proven, not assumed.
- **But the community must be a schema-valid mini-world.** `Facts` throws on a missing table,
  so every `WorldSchema` table must be present (most can be empty), plus `entity` / `site` /
  `region` for names and `site_snapshot` for the last year. It is not a loose set of tables.
- **And events must be emitted to the Legends' contracts.** Naive emission leaks raw keys and
  placeholders. Each event type + variant needs its exact participants and params:
  - `event.quarrel` needs a `civ` (realm) participant, or it leaks `{civ}`.
  - `event.vow_kept` needs a `variant` (e.g. `avenge`) and a `target`, or it leaks `Event.vow_kept`.
  - `event.vow_price.child` needs the child (`other`), who must already exist.
  - `event.secret_learned.murder` needs `victim` and `other` (the murderer).
  - Plus correct `event_cause` links, and the open-vs-secret killing distinction
    (`slain_in_duel` is open; `murdered` is a secret until discovered).
- **With the contracts met, the telling is clean** — no raw keys, and a rich story (the vow's
  cost on a child, a secret discovered years later) emerges from simple rules.

So the telling is genuinely reused; the work is emitting events correctly. That is the bulk of
this slice — a mini-chronicle that knows the event contracts, not a wrapper around the Legends.

## The people

- Each person is what the world's figures are: character (the nine traits), kin and spouse,
  friends and rivals (bonds), a goal, perhaps a vow or a secret. `Game.Base` mirrors the
  core's notions of `Figure`, `Bond`, `Goal`, `Vow` and `Grudge` in its own community state.
- They come from the world around the base, read from the package: exiles, refugees,
  wanderers, the disgraced, the ambitious — each arriving for a reason the chronicle already
  knows (a death, a disgrace, a vow, hunger). The community grows by birth and arrival and
  shrinks by death and departure.

## The drama

- The same interpersonal events the chronicle makes, on the community: befriended and
  quarrel, married and betrayed, murdered and avenged, vows sworn, kept and broken, secrets
  learned, kept and told, ambitions pursued. They use the chronicle's event vocabulary
  (`event.married`, `event.quarrel`, `event.murdered`, `event.befriended`, `event.vow_*`,
  `event.secret_*`, …) so the Legends can tell them — each emitted to its contract (above).
- A few small community chapters mirror the chronicle's interpersonal ones — `Bonds`, a
  light `Court` (marriage, quarrel, murder), `Vows`, `Secrets`, `Ambitions`. Each year they
  pick candidates, roll deterministic dice, emit events into the tables, and turn the
  community state. This is the substantial new work: a mini-chronicle of interpersonal drama
  on a small community, reusing the core's concepts but not the full `Chronicle` (which needs
  realms and sites the base does not have).
- The world's news is the weather: a war takes a son (a death, then a vengeance), a fallen
  realm sends refugees (arrivals), a lean year forces a choice. The world presses on the
  people; the people are the story.

## The player as a presence

Relational nudges, in the shape of `HandOfFate` (`Find` / `IsPossible` / `Push`): shelter an
exile, trust (befriend), reveal a secret, avenge a killing, marry two people, judge a wrong
(punish or forgive), back an ambition. Each finds a valid target in the community; pushing it
emits the event that turns a story. The world is not changed — the community is. (`HandOfFate`
itself is bound to the `Chronicle`, so this is the pattern reimplemented, not the class reused.)

## The telling

- A `Facts` is built from the community tables, and `TaleFinder` and `LegendBook` tell the
  dramatic lives among the base's people, in three languages, as they tell the world's.
- The Tales fit a community well (they are interpersonal). The novels, which span realms and
  settings, may not fit a single small community; the telling here leans on the Tales.

## Reuse and new work

- **Reuse:** the character and tie notions; the event vocabulary; `Facts`, `TaleFinder` and
  `LegendBook` for the telling (they read tables); the nudge pattern.
- **New:** the community state as a schema-valid mini-world; the small interpersonal chapters
  (the simulation); **the event-emission contracts** (participants, variants, causes, temporal
  consistency) — the bulk of the simulation; the relational nudges; arrivals and departures.
- The `Figure` class itself is bound to the `Chronicle`, so it is not reused directly; the
  community mirrors its notions and, above all, its table shape, which is what the Legends
  actually read.

## Freeze-safe

- Reads the world's people and news; writes nothing into the world's chronicle. The community
  is a local history. The frozen hashes of the worlds, backstories, chronicles and legends stay
  the same; `BaseTests` grows.
- The community's own data lives in `Game.Base`, not in `data/defs`.

## Steps within the slice

1. The community state as a schema-valid mini-world, and arrivals from the world; surface each
   person's character and ties.
2. The interpersonal chapters: bonds, marriage, quarrel, murder, vows, secrets — events
   emitted **to their contracts**, state turned.
3. The relational nudges (`Find` / `IsPossible` / `Push`).
4. The telling: build `Facts` from the community tables, reuse `TaleFinder` and `LegendBook`.
5. Goals and endings tied to the stories (slice 3).

## Testing

- Deterministic: the same seed and play give the same community and the same tales.
- The frozen world hashes are unchanged.
- The community's events tell cleanly in all three languages — **no raw keys or placeholders**
  (the spikes' leak check), as the world's do. A "community tells cleanly" regression test
  should guard the event contracts.
