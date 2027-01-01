# History Generator (C# and MonoGame)

A deterministic fantasy world and history generator, and the games played in
its worlds. The same seed always gives the same world, bit for bit, on every
operating system.

**Status: 1.0.0, release candidate.** The generator is complete, and a window shows its worlds (steps 1 to 5 of the
porting plan, and part of 6). Its histories are frozen: see [What a version promises](#what-a-version-promises). The idle game can be played and saved. This began as a C# port
that matched an existing Godot prototype exactly. Since generator 0.11.0 it goes its own way:
a seed still gives the same land as in the prototype, but its history no longer contradicts itself.

## Try it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

    dotnet test
    dotnet run --project src/App.Desktop
    dotnet run --project src/App.Cli -- generate 12345 worlds/12345
    dotnet run --project src/App.Cli -- legends worlds/12345
    dotnet run --project src/App.Cli -- tales worlds/12345
    dotnet run --project src/App.Cli -- city worlds/12345 city.svg
    dotnet run --project src/App.Cli -- verify worlds/12345
    dotnet run --project src/App.Cli -- check 100
    dotnet run --project src/App.Cli -- generate 12345 worlds/long 129 1000
    dotnet run --project src/App.Cli -- continue worlds/12345 worlds/later 5

The first is the window. It opens with the idle game: pick the ending you hope for, watch the
world live by itself, and push it at a crossroads every five years. The pace starts at 6 seconds
a year, which is for testing; the settings have the real one of 30 minutes. The world is saved
as you play, and goes on while the game is closed. "World viewer" makes
a world from a seed to look at, with its map and its legends. Add `-- --viewer` to begin there. Drag to move the map, use the wheel to zoom, and click a town to read about it.
The strip under the map goes to any year: drag it, or press play (or Space) to watch the realms rise and fall. A line tells the
great events on the way, and a click on it opens the page. The page of an event or a war shows the map of its year.
Where a war, a tale or a life leads to several places, the map numbers them in order and joins them. Rest the mouse on a name, or
tap it, for a card that says who that is.
On the first visit it offers a few doors into a world of 300 years: a person to meet, the map, all the stories, or another
world. After that it opens the world you looked at last. The seed, size, climate and age are under "World settings".

The legends are the whole history as pages that lead to one another. There is a page for each
person, realm, ruling house, place, war, relic, faith, god, monster and event, and for the first
pair and every species that came from it. The page of a
person has their family, offices, friends and rivals, and all they did; that of a house its family
tree, with a bar for each life and gold for the years on a throne; that of a realm how many people it had
in each year; that of an event what led to it and what came of it. Pick a name to open its page, or the
rest of a sentence to open the event. The search above every page looks through
everything; in a list it searches that list, which can also be narrowed to one realm or, in a long history, to one century.
"Copy" puts the open page on the clipboard as plain text. Backspace goes back a page, and Ctrl+F goes to the search.

The chapter "Realms" begins with a chart of how many towns each realm held, in the colours of the map. Rest the mouse on a
chart for the numbers of a year, or pick a year to see its map. A gold line marks the year that the map shows.

"Your story" is the desk of a writer. "Keep" at the top of a page puts a person, a place or a war there, and "Pick moments"
gives every event on the page a box to tick, or takes them all at once. The page of a novel has a link to each of its chapters. The desk puts the moments in the order they happened, names who is in them, lists
what is still open, and has room for notes. "Copy" takes it all along as text, and on a computer "Save as a text file" puts it in
the folder "History Generator" in your documents. Each world keeps its own story. The tales can be narrowed to one theme, such as
an oath, a curse or a throne.

A history has 50 years unless you ask for more: up to 1,000, with "Length of history" in the window or a last number after the
size on the command line. A small world of 1,000 years takes a few seconds on a computer.

People, places, realms, houses, faiths and gods have names as in life, such as Edmund, Ashford and
Aldmark, and each people has its own kind of names. A war is named after a place in it. Relics, books and wild
bands keep names with a meaning, such as Moonfang. The parts of the names are in `data/defs/names.json`, and
the names are drawn apart from everything else, so they never change what happens.

The chapter "Tales" is for those who look for a story. The generator reads its own history, and
finds the lives in it with the most drama: usurpers, thieves, schemers, slayers and those who became
gods. Each is told with the people around the hero and what they were to each other, how it began,
the turning point, what followed, and what is still open for a new story. Everything in a tale did
happen in that world. A tale says when someone does what another did before them, and may end years
later with those who remained. Some people swear to do one thing
with their life: to answer a killing, to come home from exile, or to make peace between two peoples. A vow lasts
for years and costs them something, and it is kept, lost or let go (`Chronicles/Vows.cs`).
Murders, thefts from the treasury and lies that nobody saw through are secrets. Someone may learn of one years later, and
keep it, live on it, hand it down or tell it (`Chronicles/Secrets.cs`). Proof goes from hand to hand, and silence costs others:
a realm may cast out the wrong one for a murder, and whoever knew better may be sorry one day, and speak. A tale also says when two rivals are family by marriage,
and when someone wants the office that a dead husband, wife or parent once held. `Legends/TaleFinder.cs` holds what makes one life a better tale than another.

Some stories are longer than a life. A saga follows a ruling house through its reigns and the burden that goes
from one ruler to the next: a curse, a family that turns on itself, or a feud with another realm. For each ruler
it says who they were to the one before, what happened, and whether they suffered the burden, made it
worse, ended it or brought it back (`Legends/SagaFinder.cs`). It also
follows one person who never ruled in it, but whose life ran through more than one reign. Not every world has one.

The story of an oath is longer still. It follows a promise that the first heroes of two peoples made to each other: who
remembered it centuries later and sent food or held back an army, who broke it, and the wars and famines of the two realms after that
(`Legends/OathFinder.cs`). It takes a century at least, so short histories have none.

The most detailed form is the outline of a novel. It takes three or four tales whose heroes stand in each other's way, and
weaves them into one plot: a beginning, a knot, a reckoning and what remained. Each chapter is seen through the eyes of
one of them, and says what they want by then, what the reader knows and they do not, and in which later chapter it
comes back. It also names the family ties between those in it, describes the customs of a realm when the story first comes there,
and tells what else happened in those years, in the order of time. Everything runs towards one scene, and the title names the
conflict in it: a throne, a secret, a lie, a murder, a duel, an oath, a law, a curse, heaven, a relic, the price of power, a heresy or
hunger (`Legends/NovelTheme.cs`). Murders and thrones are in nearly every history, so a novel about something rarer, such as hunger, a heresy or a curse, is told
if it is nearly as good as the best. A relic gets the list of all the hands it went through. A history longer than 200 years has a novel for
each age of about two centuries, with other people and if possible another theme. The outlines are the first entries of the chapter "Tales", and nothing in them is invented
(`Legends/NovelFinder.cs`). In a browser, every story there has a button that copies it as plain text.

Everyone has a portrait for writers: a look, a habit, a way to speak and a thing they always carry. Habits and speech
follow from character and skills, keepsakes from how people grew up. No two voices of a novel
have anything of it in common. Portraits are drawn when the world is told and change nothing in its history, so older worlds have them too (`Legends/LegendBook.Portraits.cs`).

Everything begins with food. The land around a site decides how its people live: they farm, herd, fish, hunt,
gather in the woods or grow mushrooms in the deep. That shapes the temper of a realm, the character of those
who grow up there, and customs such as how it buries its dead, which stay even when a people comes to live in
another way. Herds trample fields and farmers burn groves, and wars begin over it. In a lean year the ruler has to
choose: open the granaries, shut them, ask a neighbour, or take food by force. None of it is forgotten
(`Chronicles/Livelihoods.cs` and `Chronicles/Hunger.cs`, with the numbers in `data/defs/livelihoods.json`).

Work is what moves a people forward (`Chronicles/Occupations.cs`, with the 45 occupations in `data/defs/occupations.json`).
It begins hundreds of thousands of years ago with the gatherers and hunters of the first people (`History/FirstWorks.cs`)
and goes through six ages: foraging, fields, bronze, iron, steel and invention, the age of printers, clockmakers and
surgeons. Each occupation grew out of an older one. The better a realm wins its food, the more hands are free for
other work. Free hands and practised ones find new knowledge, but only where someone does the work it comes from: no
steel without smiths. New knowledge then makes new work possible, and someone is the first to do it. Which work a town
has depends on its size, its land and its goods. Where many of one occupation live they found a guild, which helps its realm, and
may lay down its tools when the taxes rise. The ruler gives in, or has the master hanged and makes an enemy
of the family.

Customs move people too (`Chronicles/Traditions.cs`). Someone breaks the law of the realm for a reason of their own,
such as an old enemy, an empty treasury or a child who starved, and the ruler punishes
them or lets a friend go, which the victim remembers. A guest who is killed can bring a war. A family with two
peoples in it quarrels over a grave, and a conqueror forbids the burials of a town until someone defies the ban.
At a feast, people become friends or enemies, or make peace and give up their plots.

Mortals can become gods. Whoever walks the path of ascension has a reason, such as a murdered spouse,
a disgrace or the fear of death, and the later stages take something from them: faith, mercy, joy, or
the memory of someone dear. On the throne of heaven they still remember who they were. A new god may
bless a child or a disciple, or come for a killer, sometimes too late. `Chronicles/MortalTies.cs` holds
the reasons, the prices and the memories.

There are four ways to ascend, each with its own strength, price and danger (`Chronicles/Ways.cs`, with the numbers in
`data/defs/ascension.json`): stillness is slow and safe for the mind, the sword grows by duels, blood is
fast but every realm hunts it, and incense lives on the prayers of a flock. Masters found schools, which
pass from head to head, split when someone is passed over, feud, are outlawed and destroyed, or die out
(`Chronicles/Schools.cs`).

The chapter "Gods and cultivation" of the Legends Viewer brings this together: the gods on their thrones and the fallen
ones, the four ways, the five stages, and everyone who walked the path. The page of a god who was a mortal tells the
whole climb (`Legends/LegendPages.Heaven.cs`).

The ways grow too. A gifted master writes a book, which is swifter, safer or fiercer than the bare way, or
joins two ways in one. The school learns from it, or calls it a heresy and drives its author out. When
the last reader is gone the book is lost, until someone finds it. A few were lost before the chronicle
begins (`Chronicles/Canons.cs`). In a history of centuries many books lie lost, but only now and then is one
found, so most people still set out for a reason of their own. All four ways stay alive, and
about once in a hundred years a mortal takes a throne.

The others are the command line tool.

A city plan follows from the history (`Cities/`). The city grows ward by ward as its people did, and houses have the colour
of the time when their ward was built. A wall stands where the city ended in the year a ruler paid for it, and a city that
outgrows it gets another. Temples, halls, guilds, tombs of saints, plagues and battles are those of the chronicle, trades live where
their work is best done, and the river, the shore and the roads are those of the map. The plan is worked out from a finished
world and the `layout_seed` of the site, so it changes no history, and old worlds have plans too. The viewer shows it on the page of a place. Dwarves cut
galleries off the four ways of a hall inside a mountain (`HallPlanner`), elves live in great trees that bridges tie together
(`GrovePlanner`), and orcs pitch the tents of each clan around its own fire (`CampPlanner`). Towers, monasteries and lairs have no plan.

It also runs in a web browser, on a phone too:

    dotnet workload install wasm-tools
    python3 tools/make_web_page.py web
    python3 -m http.server --directory web

`--viewer` after `web` makes a page that begins with the world viewer.

`generate` makes a whole world and writes it to a folder. `legends` tells its history as
Markdown; add `zh_Hans` or `id` for Chinese or Indonesian. `tales` tells only the best stories in it,
in the same languages. `city` draws the plan of a city as an SVG image, the largest capital unless you
give the number of another site. `verify` checks a world against
its content hash. `continue` makes the same world some years later. `check` makes many worlds and looks for contradictions in their history, such
as the dead who act or a realm without a town. `terrain`, `backstory` and `chronicle` print the hashes of each layer and
table of a seed, to find where two versions differ.

## Use a world in a game

[docs/world-format.md](docs/world-format.md) explains every file, table, column, type of event and story seed of a world, how an
event becomes a sentence in each language, how a history goes on, and how to ask the usual questions in SQL.
[docs/world-format.json](docs/world-format.json) lists all keys for tools. Both are written by `historygen format docs`,
and the tests fail if they miss something.

A small base-building game shows that this is enough: choose "Found a base" beside a world. It proposes places (good soil, ore,
a border between enemies, a ruin), tells who lives around them, whom they hate and why, and lets the history go on for five years at
a time. `Game.Base` takes every fact from the world package. The history does not know of the base yet, so its neighbours do not
react to it.

## What it will do

- Build a world: terrain, climate, rivers, biomes, regions and resources.
- Tell where its peoples come from: one pair of creatures, whose children the gods shaped into
  humans, dwarves, elves and orcs over hundreds of thousands of years. Each world has its own tree.
- Remember the age of heroes: the first hero of each people, the oaths they swore to each other, and
  the one that was broken. Its curse follows a ruling house into the chronicle, where a ruler can
  suffer it, mock it or lift it (`History/Myths.cs`, `Chronicles/OldOaths.cs`, `data/defs/myths.json`).
  An oath binds the rulers who come after. They keep it, or break it with a war, by letting the other people
  starve, or by not coming to the stone, and an oath that had lifted the curse brings it back when it breaks.
- Give a child on the throne a regent, who decides for them. When the child is grown, the regent gives the
  seal back or clings to it, and then the ruler has to take it (`Chronicles/Regents.cs`).
- Keep one line of time from that pair until today, in five ages without a gap: of the First Pair,
  of the Peoples, of Heroes, of Realms and of Chronicles. `Facts.Ages` gives them to a game, and the last one
  grows with every year that is played.
- Give it a past: races, realms, dynasties, faiths, wars, ruins and relics.
- Play 50 to 1,000 years of history month by month, and store it in a SQLite database. In a long history the far
  provinces of the great realms break away from the second century on, so new realms keep rising (`Chronicles/Uprisings.cs`).
- Tell that history in English, Simplified Chinese and Indonesian.
- Let games use it: an idle game in which you are Fate and push a history that runs by
  itself towards an ending, a roguelike set in the world's ruins, and a
  base-building game whose neighbours keep making history.

## Structure

`Game.Delve` and `App.Android` are planned; the others exist. `Game.Base` is a proof so far, not a whole game.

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
rest builds without the WebAssembly tools. The tests of a pull request build its page too.

| Folder | Contents |
|---|---|
| `src/` | The projects |
| `data/defs/` | Races, biomes, goods, techs and other definitions, as JSON |
| `assets/fonts/` | Noto Sans SC for every language, and Alegreya and Grenze Gotisch for two of the themes, cut down by `tools/make_font.py` to the characters we need |
| `assets/themes/` | How the client looks: colours, fonts, ornaments and map. `manuscript.json` is the Legends Viewer, `night.json` the idle game, and `illuminated.json` a richer manuscript that nothing uses yet |
| `locale/` | Every text in English, Simplified Chinese and Indonesian, as gettext files |
| `docs/` | The reference of the world format |
| `tests/reference/` | What known worlds are like: the hashes of 162 backstories and 164 chronicles of up to 1,000 years, the texts of 61 worlds, and one whole world. The land of 102 worlds is still that of the Godot prototype |

## Rules of the core

A world must come out the same on every computer, so in `HistoryGen.Core`:

- All maths is on whole numbers. A test fails on any `float`, `double` or `decimal`.
- Random numbers come only from `SeedStreams`. The build refuses `System.Random`,
  clocks, `GetHashCode()` and file access.
- Integer overflow is an error, except in the random number code, where it is intended.

## When the history changes

Any change to the history of a known seed fails the tests. If the change is meant:

1. Raise `WorldBuilder.GeneratorVersion`. Saves of the idle game made with older rules can then
   no longer be continued.
2. Run the tests with `UPDATE_REFERENCE=1` to write `tests/reference/` anew.
3. Run `historygen format docs`, which adds new types of events and keys to the reference. For a rare one, let it make more worlds,
   as in `format docs 500 100`.
4. Run the tests again without `UPDATE_REFERENCE`. `WorldCheckTests` must pass: it looks for contradictions in about
   100 worlds, with up to 1,000 years. Its rules are in `src/HistoryGen.Package/WorldCheck.cs`.

## What a version promises

For every 1.x:

- **Same history.** The same seed, world size, land share, climate and number of years give the same history. A history that
  contradicts itself waits for 2.0, and only its telling is mended. A seed that crashes is fixed at once.
- **Old worlds open.** A newer version opens and continues every world of an older one. 2.0 need not.

| Change | Earliest version |
|---|---|
| Sentences, translations, screens, speed | 1.0.1 |
| Which novels and tales are picked, a new language, a new setting that leaves other worlds as they are | 1.1 |
| New tables, or new columns at the end of a table (see `WorldSchema`) | 1.1 |
| Events, odds, names, definitions that change a history, anything removed or renamed | 2.0 |

The rules of the games are not part of this. They have versions of their own.

1.0.0 is a release candidate first. If a fault turns up that forces another history, the next candidate has it, and worlds
of the first candidate do not go on. After two weeks without such a fault the candidate is 1.0. A world made by the
candidate stays in `tests/reference`, and every 1.x has to open it and go on with it. The tests refuse to write the frozen
histories anew.

`tests/BrowserCheck` makes six reference worlds with the runtime of browsers and compares them. It runs once a week, beside
the tests on Windows, macOS and Linux.

## Porting plan

1. Random streams, noise, elevation, and the world package reader and writer (done)
2. The other world passes: climate, water, biomes, regions and resources (done)
3. Backstory: realms, ruins, wars, faiths, dynasties, relics and story seeds (done)
4. The chronicle: courts, wars, trade, technology, gods, disasters and monsters (done)
5. Legends in three languages, and the command line tool (done)
6. MonoGame client (the window, the map and the texts are done) and the roguelike (postponed)
7. Base-building game (postponed)
8. Idle game: the rules and the first playable screens, saving and the shelf of finished
   worlds are done; more save slots come next. `historygen fate` plays it in many
   worlds with simulated players and prints how often each ending comes true

## License

All rights reserved. See [LICENSE](LICENSE). The fonts in `assets/fonts/` are not ours: they are
under the SIL Open Font License ([Noto Sans SC](assets/fonts/OFL.txt), [Alegreya](assets/fonts/Alegreya-OFL.txt),
[Grenze Gotisch](assets/fonts/GrenzeGotisch-OFL.txt)).
