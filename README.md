# History Generator (C# and MonoGame)

A deterministic fantasy world and history generator, and the games played in
its worlds. The same seed always gives the same world, bit for bit, on every
operating system.

**Status: planning.** There is no playable code here yet. This is a C# port of
an existing Godot prototype.

## What it will do

- Build a world: terrain, climate, rivers, biomes, regions and resources.
- Give it a past: races, realms, dynasties, faiths, wars, ruins and relics.
- Play 50 years of history month by month, and store it in a SQLite database.
- Tell that history in English, Simplified Chinese and Indonesian.
- Let games read it: a roguelike set in the world's ruins, and a
  base-building game whose neighbours keep making history.

## Planned structure

| Project | Purpose |
|---|---|
| `HistoryGen.Core` | World, backstory, chronicle and text. Integer maths only, no dependencies |
| `HistoryGen.Package` | Reads and writes a world: SQLite, compressed grid, manifest, content hash |
| `Game.Delve` | Roguelike rules, without drawing |
| `Game.Base` | Base-building rules, without drawing |
| `Client` | Screens, input, rendering and UI. The only project that uses MonoGame |
| `App.Desktop`, `App.Android`, `App.Cli` | The programs people run |

Planned on .NET 10 and MonoGame 3.8.6.

## Porting plan

1. Random streams, noise, and the world package reader and writer
2. World passes
3. Backstory
4. The 50-year chronicle
5. Legends in three languages, and the command line tool
6. MonoGame client and the roguelike
7. Base-building game

Each step is finished only when its output matches the prototype exactly.

## License

All rights reserved. See [LICENSE](LICENSE).
