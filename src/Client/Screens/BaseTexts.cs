using Client.Ui;
using Game.Base;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;

namespace Client.Screens;

/// <summary>What the base-building game says, in the language of a book.</summary>
public sealed class BaseTexts(BaseGame game, WorldView world, LegendBook book)
{
    private Phrasebook Phrases => book.Phrases;

    public static string NameOf(SpotKind kind, Phrasebook phrases) => phrases["base.kind_" + kind.ToString().ToLowerInvariant()];

    /// <summary>All there is to know about a place before anyone settles there, and after.</summary>
    public IEnumerable<TextBlock> TellPlace(Spot spot)
    {
        Neighbourhood around = game.Explore(spot);
        GridCell cell = game.CellAt(spot.X, spot.Y);
        yield return Heading("base.here");
        string[] about =
        [
            Phrases.Fill("base.place",
                ("region", NameOfRegion(around.Region)), ("biome", Phrases[world.Land.Biomes[cell.BiomeId].Key]), ("fertility", cell.Fertility),
                ("temperature", cell.Temperature), ("rainfall", cell.Rainfall)),
            cell.RiverFlow > 0 ? Phrases["base.river"] : "",
            around.Owner is { } owner ? Say("base.land_of", ("civ", Realm(owner))) : Phrases["base.land_free"],
            around.Resources.Count > 0 ? Phrases.Fill("base.digs", ("goods", Phrases.Join(around.Resources.Select(r => Phrases[r.Key])))) : "",
        ];
        yield return new TextBlock(TextStyle.Body, Together(about));

        yield return Heading("base.neighbours");
        foreach (Neighbour neighbour in around.Neighbours)
        {
            yield return new TextBlock(TextStyle.Item, Together([.. TellNeighbour(neighbour)]));
        }
        if (around.Ruin is { } ruin)
        {
            yield return Heading("base.ruin");
            yield return new TextBlock(TextStyle.Body, Together(
            [
                Say("base.ruin_way", ("site", Site(ruin.Site)), ("way", Tell(ruin.Way))),
                book.Tell(ruin.Fall),
                ruin.Relics.Count > 0 ? Say("base.relics", ("relics", Phrases.Join(ruin.Relics.Select(r => book.Display("artifact", r))))) : "",
            ]));
        }
        if (around.Beast is { } beast)
        {
            yield return Heading("base.beast");
            yield return new TextBlock(TextStyle.Body,
                Say("base.beast_way", ("beast", book.Display("figure", beast.Figure)), ("site", Site(beast.Lair)), ("way", Tell(beast.Way))));
        }
        if (around.Rumours.Count > 0)
        {
            yield return Heading("base.rumours");
            foreach (Fact rumour in around.Rumours)
            {
                yield return new TextBlock(TextStyle.Item, book.TellSeed(rumour));
            }
        }
    }

    public IEnumerable<TextBlock> TellHome(Spot home) =>
    [
        new TextBlock(TextStyle.Title, Say("base.founded", ("region", NameOfRegion((int)game.CellAt(home.X, home.Y).RegionId)), ("year", game.Year))),
        new TextBlock(TextStyle.Body, Phrases["base.unseen"]),
    ];

    /// <summary>What the last years brought.</summary>
    public IEnumerable<TextBlock> Tell(Game.Base.News news)
    {
        yield return new TextBlock(TextStyle.Heading, Phrases.Fill("base.changed", ("from", news.FromYear), ("to", news.ToYear)));
        foreach (Change change in news.Changes)
        {
            yield return new TextBlock(TextStyle.Item, Tell(change));
        }
        if (news.Changes.Count == 0)
        {
            yield return new TextBlock(TextStyle.Body, Phrases["base.changed_nothing"]);
        }
        if (news.Events.Count > 0)
        {
            yield return Heading("base.happened");
            foreach (Fact e in news.Events)
            {
                yield return new TextBlock(TextStyle.Item, book.Tell(e));
            }
        }
    }

    private IEnumerable<string> TellNeighbour(Neighbour neighbour)
    {
        yield return Say("base.neighbour",
            ("civ", Realm(neighbour.Realm)), ("people", Phrases.Number(neighbour.People)),
            ("livelihood", neighbour.Livelihood is { } way ? Phrases[way] : "?"), ("site", Site(neighbour.Site)), ("way", Tell(neighbour.Way)));
        if (neighbour.Ruler is { } ruler)
        {
            yield return Say("base.ruler",
                ("ruler", book.Display("figure", ruler)), ("age", game.Year - book.Facts.Get("figure", ruler).Number("birth_year")));
        }
        if (neighbour.Gods.Count > 0)
        {
            yield return Say("base.gods", ("gods", Phrases.Join(neighbour.Gods.Select(TellGod))));
        }
        if (neighbour.Grudge is { } grudge)
        {
            yield return Say("base.grudge",
                ("feeling", Phrases[grudge.Standing > -50 ? "legends.unfriendly" : "legends.hostile"]), ("other", Realm(grudge.Realm)));
            if (grudge.Reason is { } reason)
            {
                yield return Phrases.Fill("base.reason", ("event", book.Tell(reason)));
            }
        }
    }

    private string Tell(Change change)
    {
        string civ = change.Realm is { } realm ? Realm(realm) : "";
        return change.Kind switch
        {
            ChangeKind.Land when change.To is { } owner => Say("base.change_land", ("to", Realm(owner))),
            ChangeKind.Land => Phrases["base.change_land_free"],
            ChangeKind.Ruler => Say("base.change_ruler", ("civ", civ), ("from", Figure(change.From)), ("to", Figure(change.To))),
            ChangeKind.People => Say(change.To > change.From ? "base.change_grown" : "base.change_shrunk",
                ("civ", civ), ("from", Phrases.Number(change.From!.Value)), ("to", Phrases.Number(change.To!.Value))),
            ChangeKind.Standing => Say(change.To > change.From ? "base.change_warmer" : "base.change_colder", ("civ", civ), ("other", Realm(change.Other!.Value))),
            _ => Say("base.change_fall", ("civ", civ)),
        };
    }

    private string Tell(Way way) => Phrases.Fill(way.Cells == 1 ? "base.way_one" : "base.way",
        ("cells", way.Cells), ("direction", Phrases[$"base.dir_{way.Direction}"]));

    /// <summary>"Oran (war)".</summary>
    private string TellGod(int god) => Phrases.Fill("legends.with_note", ("name", book.Display("entity", god)),
        ("note", Phrases[book.Facts.Get("entity", god).Json("values_json").GetProperty("domain").GetString()!]));

    private string NameOfRegion(int region) => book.NameOf(book.Facts.Get("region", region).Text("name_slots"));

    private string Realm(int id) => book.Display("entity", id);

    private string Site(int id) => book.Display("site", id);

    private string Figure(int? id) => id is { } known ? book.Display("figure", known) : Phrases["ui.vacant"];

    private TextBlock Heading(string key) => new(TextStyle.Heading, Phrases[key]);

    /// <summary>A sentence that may begin with a name such as "the Kingdom of Halavia".</summary>
    private string Say(string key, params (string Name, Word Value)[] values) =>
        Phrases.Fill(key, values) is { Length: > 0 } text ? char.ToUpperInvariant(text[0]) + text[1..] : "";

    /// <summary>Sentences in one paragraph. Chinese has no spaces between them.</summary>
    private string Together(IReadOnlyList<string> sentences) =>
        string.Join(" ", sentences.Where(s => s.Length > 0)).Replace("。 ", "。", StringComparison.Ordinal);
}
