# History Generator (C# and MonoGame)

A deterministic fantasy world and history generator, and the games played in
its worlds. The same seed always gives the same world, bit for bit, on every
operating system.

**Status: steps 1 to 5 of 7 are done** (see the porting plan). There is nothing to play
yet. This is a C# port of an existing Godot prototype, which stays the reference:
a step counts as done when its output matches the prototype exactly.

## Try it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

    dotnet test
    dotnet run --project src/App.Cli -- generate 12345 worlds/12345
    dotnet run --project src/App.Cli -- legends worlds/12345
    dotnet run --project src/App.Cli -- verify worlds/12345

`generate` makes a whole world and writes it to a folder. `legends` tells its history as
Markdown; add `zh_Hans` or `id` for Chinese or Indonesian. `verify` checks a world against
its content hash. `terrain`, `backstory` and `chronicle` print the hashes of each layer and
table of a seed, to find where two versions differ.

## What it will do

- Build a world: terrain, climate, rivers, biomes, regions and resources.
- Give it a past: races, realms, dynasties, faiths, wars, ruins and relics.
- Play 50 years of history month by month, and store it in a SQLite database.
- Tell that history in English, Simplified Chinese and Indonesian.
- Let games read it: a roguelike set in the world's ruins, and a
  base-building game whose neighbours keep making history.

## Structure

`HistoryGen.Core`, `HistoryGen.Package` and `App.Cli` exist; the others are planned.

| Project | Purpose |
|---|---|
| `HistoryGen.Core` | World, backstory, chronicle and text. Integer maths only, no dependencies |
| `HistoryGen.Package` | Reads and writes a world: SQLite, compressed grid, manifest, content hash |
| `Game.Delve` | Roguelike rules, without drawing |
| `Game.Base` | Base-building rules, without drawing |
| `Client` | Screens, input, rendering and UI. The only project that uses MonoGame |
| `App.Desktop`, `App.Android`, `App.Cli` | The programs people run |

Built on .NET 10, with MonoGame 3.8.6 planned for the client.

| Folder | Contents |
|---|---|
| `src/` | The projects |
| `data/defs/` | Races, biomes, goods, techs and other definitions, as JSON |
| `locale/` | Every text in English, Simplified Chinese and Indonesian, as gettext files |
| `tests/reference/` | Made by the Godot prototype (generator 0.10.0): the golden hashes, the hashes of 102 other lands, 162 backstories, 158 chronicles and the texts of 59 worlds, and one whole world |

## Rules of the core

A world must come out the same on every computer, so in `HistoryGen.Core`:

- All maths is on whole numbers. A test fails on any `float`, `double` or `decimal`.
- Random numbers come only from `SeedStreams`. The build refuses `System.Random`,
  clocks, `GetHashCode()` and file access.
- Integer overflow is an error, except in the random number code, where it is intended.

## Porting plan

1. Random streams, noise, elevation, and the world package reader and writer (done)
2. The other world passes: climate, water, biomes, regions and resources (done)
3. Backstory: realms, ruins, wars, faiths, dynasties, relics and story seeds (done)
4. The 50-year chronicle: courts, wars, trade, technology, gods, disasters and monsters (done)
5. Legends in three languages, and the command line tool (done)
6. MonoGame client and the roguelike
7. Base-building game

## License

All rights reserved. See [LICENSE](LICENSE).
