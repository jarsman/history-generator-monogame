# The road ahead

What comes after 1.0.0, and which version each kind of change belongs to. The promise
itself is in the README, under "What a version promises"; this page plans the work.
The backlog lives in the issues tagged `1.0.1` and `2.0`.

## 1.0.0 — the release candidate

The histories were frozen on 26 December 2026 (`v1.0.0-rc.1`). If no fault that forces
another history turns up within two weeks, the candidate becomes 1.0 around 9 January 2027.
A fault means a next candidate: worlds of the old one do not go on, and the two weeks begin again.

Until then the work is looking for faults, not adding features:

    dotnet run --project src/App.Cli -- check 500 1000
    dotnet run --project src/App.Cli -- format docs 500 100
    dotnet run --project src/App.Cli -- fate 300

Read whole novels and legends too: `WorldCheck` finds structural lies, not narrative ones.
Faults that 1.x may not fix are collected in #67. A seed that crashes is fixed at once.

## 1.0.1 — mending what is there

Nothing here changes a history, so it may land while the candidate is proving itself:

- #70 — world folder writes that survive a crash, and no stale definitions
- #71 — `Pcg32.Range` over the full int range, and a guard on `ChancePermille`
- #72 — version strings that `System.Version` cannot parse
- #73 — `grid.bin` payload checked before the cells are allocated
- #74 — a cap on crossroads redraws before the draw streams can collide

Sentences, translations, screens and speed belong here too.

## 1.1 — adding without changing

New tables, or new columns at the end of a table. A new language. Which novels and tales
are picked. A new setting that leaves other worlds as they are. The growth of `Game.Base`
and more save slots for the idle game.

## 2.0 — another history

Events, odds, names and definitions that change a history; anything removed or renamed.
2.0 need not continue the worlds of 1.x, but the reference world of 1.0 must still open.

- #66 — the chronicle learns of player bases, and neighbours react
- #67 — the faults that 1.x could not fix
- #68 — schema removals and renames
- #69 — the inbox for ideas that change a history

## The games

`Game.Fate`, `Game.Base` and a future `Game.Delve` have versions of their own; their rules
are not part of the generator's promise. `Game.Delve` and `App.Android` are postponed,
and block nothing.

## Which version a change belongs to

| Change | Earliest version |
|---|---|
| Sentences, translations, screens, speed | 1.0.1 |
| Which novels and tales are picked, a new language, a new setting that leaves other worlds as they are | 1.1 |
| New tables, or new columns at the end of a table | 1.1 |
| Events, odds, names, definitions that change a history, anything removed or renamed | 2.0 |
