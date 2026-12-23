# History Generator (C# and MonoGame)

A deterministic fantasy world and history generator, and the games played in
its worlds. The same seed always gives the same world, bit for bit, on every
operating system.

**Status: the generator is complete, and a window shows its worlds** (steps 1 to 5 of the
porting plan, and part of 6). The idle game can be played and saved. This is a
C# port of an existing Godot prototype, which stays the reference: a step counts as done
when its output matches the prototype exactly.

## Try it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

    dotnet test
    dotnet run --project src/App.Desktop
    dotnet run --project src/App.Cli -- generate 12345 worlds/12345
    dotnet run --project src/App.Cli -- legends worlds/12345
    dotnet run --project src/App.Cli -- verify worlds/12345

The first is the window. It opens with the idle game: pick the ending you hope for, watch the
world live by itself, and push it at a crossroads every five years. The pace starts at 6 seconds
a year, which is for testing; the settings have the real one of 30 minutes. The world is saved
as you play, and goes on while the game is closed. "World viewer" makes
a world from a seed to look at, with the history of its realms and towns. Drag to move the map, use the wheel to zoom, and click a town to read about it.
The others are the command line tool.

It also runs in a web browser, on a phone too:

    dotnet workload install wasm-tools
    python3 tools/make_web_page.py web
    python3 -m http.server --directory web

`generate` makes a whole world and writes it to a folder. `legends` tells its history as
Markdown; add `zh_Hans` or `id` for Chinese or Indonesian. `verify` checks a world against
its content hash. `terrain`, `backstory` and `chronicle` print the hashes of each layer and
table of a seed, to find where two versions differ.

## What it will do

- Build a world: terrain, climate, rivers, biomes, regions and resources.
- Give it a past: races, realms, dynasties, faiths, wars, ruins and relics.
- Play 50 years of history month by month, and store it in a SQLite database.
- Tell that history in English, Simplified Chinese and Indonesian.
- Let games use it: an idle game in which you are Fate and push a history that runs by
  itself towards an ending, a roguelike set in the world's ruins, and a
  base-building game whose neighbours keep making history.

## Structure

`Game.Delve`, `Game.Base` and `App.Android` are planned; the others exist.

| Project | Purpose |
|---|---|
| `HistoryGen.Core` | World, backstory, chronicle and text. Integer maths only, no dependencies |
| `HistoryGen.Package` | Reads and writes a world: SQLite, compressed grid, manifest, content hash |
| `Game.Fate` | Idle game rules, without drawing |
| `Game.Delve` | Roguelike rules, without drawing |
| `Game.Base` | Base-building rules, without drawing |
| `Client` | Screens, input, rendering and UI. The only project that uses MonoGame |
| `App.Desktop`, `App.Web`, `App.Android`, `App.Cli` | The programs people run |

Built on .NET 10. The client uses MonoGame 3.8.6 to draw, and Myra for buttons and lists.
The browser needs the preview of MonoGame 3.8.7. `App.Web` is not in the solution, so the
rest builds without the WebAssembly tools.

| Folder | Contents |
|---|---|
| `src/` | The projects |
| `data/defs/` | Races, biomes, goods, techs and other definitions, as JSON |
| `assets/fonts/` | Noto Sans SC, cut down by `tools/make_font.py` to the characters we need |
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
6. MonoGame client (the window, the map and the texts are done) and the roguelike (postponed)
7. Base-building game (postponed)
8. Idle game: the rules and the first playable screens and saving are done; the shelf of
   finished worlds and more save slots come next. `historygen fate` plays it in many
   worlds with simulated players and prints how often each ending comes true

## License

All rights reserved. See [LICENSE](LICENSE). The font in `assets/fonts/` is not ours: it is
under the [SIL Open Font License](assets/fonts/OFL.txt).
