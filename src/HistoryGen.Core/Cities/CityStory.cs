using System.Text.Json;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;

namespace HistoryGen.Core.Cities;

/// <summary>What the history of a world says about one city, as far as it can be seen in its streets.</summary>
public sealed class CityStory
{
    /// <summary>The kinds of sites that have a plan.</summary>
    private static readonly string[] PlannedTypes =
        ["site.city", "site.town", "site.village", "site.hamlet", "site.fortress", "site.mine_hall", "site.forest_retreat", "site.camp"];

    private readonly Facts _facts;
    private readonly Fact[] _events;

    public CityStory(Facts facts, int siteId)
    {
        _facts = facts;
        Site = facts.Get("site", siteId);
        Id = siteId;
        _events = [.. facts["event"].Where(e => e.NumberOrNull("site_id") == siteId)];
        People = [.. facts["site_snapshot"].Where(s => s.Number("site_id") == siteId).Select(s => (s.Number("year"), s.Number("population")))];
        Races = [.. Site.Json("population_json").EnumerateObject().Select(r => (r.Name, r.Value.GetInt32())).OrderByDescending(r => r.Item2)];
        Trades = [.. facts["site_occupation"].Where(o => o.Number("site_id") == siteId)
            .Select(o => (o.Text("occupation_key"), o.Number("workers"))).OrderByDescending(o => o.Item2).ThenBy(o => o.Item1, StringComparer.Ordinal)];
        Realm = Site.NumberOrNull("owner_entity_id") is { } owner ? facts.Get("entity", owner) : null;
        IsCapital = Realm?.NumberOrNull("capital_site_id") == siteId;
        CapitalSince = IsCapital
            ? _events.Where(e => e.Text("type") is "event.capital_moved" or "event.civ_founded" or "event.civ_seceded" or "event.civ_settled")
                .Select(e => e.Number("year")).DefaultIfEmpty(0).Max()
            : null;
    }

    public int Id { get; }

    public Fact Site { get; }

    /// <summary>The realm that holds it, or null for a place without one.</summary>
    public Fact? Realm { get; }

    public bool IsCapital { get; }

    /// <summary>Since when it is the seat of its realm, or null if it is not.</summary>
    public int? CapitalSince { get; }

    /// <summary>How many lived there in each year of the chronicle.</summary>
    public IReadOnlyList<(int Year, int People)> People { get; }

    public int PeopleNow => People.Count > 0 ? People[^1].People : 0;

    /// <summary>The most numerous first.</summary>
    public IReadOnlyList<(string Key, int People)> Races { get; }

    /// <summary>The most common first.</summary>
    public IReadOnlyList<(string Key, int Workers)> Trades { get; }

    /// <summary>Whether there is a plan for this kind of place. Towers, monasteries and lairs have none.</summary>
    public static bool HasPlan(Fact site) => PlannedTypes.Contains(site.Text("type")) && site.Text("state") is not ("state.ruined" or "state.abandoned");

    /// <summary>The largest living capital that has a plan, or else the largest place that has one.</summary>
    public static int? MostNotable(Facts facts)
    {
        HashSet<int> seats = [.. facts.LivingRealms.Select(r => r.NumberOrNull("capital_site_id")).OfType<int>()];
        return facts["site"].Where(HasPlan)
            .OrderByDescending(s => seats.Contains(s.Number("site_id")))
            .ThenByDescending(s => s.Json("population_json").EnumerateObject().Sum(r => r.Value.GetInt32()))
            .ThenBy(s => s.Number("site_id")).Select(s => (int?)s.Number("site_id")).FirstOrDefault();
    }

    public int PeopleIn(int year) => People.Count == 0 ? 0 : People[Math.Clamp(year - People[0].Year, 0, People.Count - 1)].People;

    /// <summary>What happened here, in the order of time.</summary>
    public IEnumerable<Fact> Events(params string[] types) => _events.Where(e => types.Contains(e.Text("type")));

    /// <summary>What rulers paid for: walls, a temple, a hall or a road.</summary>
    public IEnumerable<Fact> Works(string work) =>
        Events("event.works_built").Where(e => e.Json("params_json").GetProperty("work_key").GetString() == work);

    /// <summary>The guilds that still have their seat here.</summary>
    public IEnumerable<Fact> Guilds => _facts["entity"].Where(e => e.Text("type") == "entity.guild" && !e.Has("ended_event_id")
        && e.Json("values_json").TryGetProperty("site", out JsonElement seat) && seat.GetInt32() == Id);

    /// <summary>Whom an event is about, by the part they play in it.</summary>
    public int? PartyOf(Fact e, string role) =>
        _facts.ParticipantsOf(e).FirstOrDefault(p => p.Text("role") == role)?.Number("ref_id");

    /// <summary>The living places nearest to this one, for the roads that lead there.</summary>
    public IEnumerable<Fact> Neighbours => _facts["site"]
        .Where(s => s.Number("site_id") != Id && s.Text("type") != "site.lair" && s.Has("owner_entity_id"))
        .OrderBy(s => (long)WayTo(s).SquaredLength).ThenBy(s => s.Number("site_id"));

    public Spot WayTo(Fact site) => new(site.Number("cell_x") - Site.Number("cell_x"), site.Number("cell_y") - Site.Number("cell_y"));

    /// <summary>The seat of the realm that this one fought here, for the side from which its army came.</summary>
    public Fact? SeatOfEnemy(Fact battle) => new[] { "victor", "loser" }.Select(role => PartyOf(battle, role))
        .Where(id => id is not null && id != Realm?.Number("entity_id"))
        .Select(id => _facts.Get("entity", id!.Value).NumberOrNull("capital_site_id"))
        .Where(id => id is not null && id != Id).Select(id => _facts.Get("site", id!.Value)).FirstOrDefault();
}

/// <summary>The land right around a city: where its water is and where it flows.</summary>
internal sealed class CityLand
{
    private static readonly Spot[] Directions =
        [new(0, -1000), new(707, -707), new(1000, 0), new(707, 707), new(0, 1000), new(-707, 707), new(-1000, 0), new(-707, -707)];

    /// <param name="biomes">The keys of the biomes, by their ids.</param>
    public CityLand(IReadOnlyList<GridCell> cells, int size, int x, int y, IReadOnlyList<string> biomes)
    {
        GridCell here = cells[y * size + x];
        BiomeKey = biomes[here.BiomeId];
        long most = 0;
        var shore = new Spot(0, 0);
        for (int d = 0; d < Directions.Length; d++)
        {
            Spot step = StepOf(d);
            if (x + step.X < 0 || y + step.Y < 0 || x + step.X >= size || y + step.Y >= size)
            {
                continue;
            }
            GridCell near = cells[(y + step.Y) * size + x + step.X];
            if (biomes[near.BiomeId] is "biome.ocean" or "biome.lake")
            {
                shore += Directions[d];
                WaterSides++;
            }
            else if (near.RiverFlow > most && near.FlowDirection == (d + 4) % 8)
            {
                most = near.RiverFlow;
                ComesFrom = Directions[d];
            }
        }
        if (WaterSides > 0)
        {
            Shore = shore.Length < 300 ? Directions[2] : shore;
        }
        if (here.RiverFlow > 0 && here.FlowDirection < 8)
        {
            GoesTo = Directions[here.FlowDirection];
            ComesFrom ??= new Spot(-GoesTo.Value.X, -GoesTo.Value.Y);
            RiverWidth = Math.Clamp(80 + 12 * Geometry.Root(here.RiverFlow), 100, 700);
        }
    }

    public string BiomeKey { get; }

    /// <summary>The direction of the sea or a lake, if one of the cells around is water.</summary>
    public Spot? Shore { get; }

    /// <summary>How many of the eight cells around are water.</summary>
    public int WaterSides { get; }

    public Spot? ComesFrom { get; }

    /// <summary>Where the river goes, if there is one.</summary>
    public Spot? GoesTo { get; }

    public int RiverWidth { get; }

    private static Spot StepOf(int direction) => new(Math.Sign(Directions[direction].X), Math.Sign(Directions[direction].Y));
}
