using System.Diagnostics.CodeAnalysis;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;

namespace Client.Maps;

public enum MarkerKind
{
    Town,

    /// <summary>The seat of a living realm.</summary>
    Seat,
    Ruin,

    /// <summary>The home of a living beast.</summary>
    Lair,
    EmptyLair,
}

/// <param name="Rank">How large the site is: 0 for the smallest kinds.</param>
public sealed record MapMarker(int SiteId, int X, int Y, MarkerKind Kind, int Rank);

/// <summary>Where the name of a realm belongs.</summary>
/// <param name="Cells">How much land it has.</param>
public sealed record RealmMark(int Id, int X, int Y, int Cells);

/// <summary>What the map shows of a world, ready to be painted.</summary>
public sealed class MapData
{
    private readonly HistoryDefinitions _history;
    private readonly int[] _owners;
    private readonly Dictionary<int, SiteMark> _marks = [];
    private Dictionary<int, int> _realmNumbers = [];
    private Atlas? _atlas;
    private int _year;
    private RealmMark[]? _realms;

    public MapData(IReadOnlyList<GridCell> cells, int size, WorldDefinitions land, HistoryDefinitions history, Facts facts)
    {
        Cells = cells;
        Size = size;
        Land = land;
        _history = history;
        _owners = new int[cells.Count];
        Read(facts);
    }

    /// <summary>Follows a history that went on: who owns the land now, and which sites stand. The land itself stays.</summary>
    [MemberNotNull(nameof(Markers), nameof(Places))]
    public void Read(Facts facts)
    {
        _atlas = null;
        _realms = null;
        Array.Clear(_owners);
        foreach (Fact run in facts["territory_run"])
        {
            int row = run.Number("cell_y") * Size;
            _owners.AsSpan(row + run.Number("x0"), run.Number("x1") - run.Number("x0") + 1).Fill(run.Number("entity_id"));
        }
        _realmNumbers = facts.Realms.Select((r, i) => (Id: r.Number("entity_id"), Number: i)).ToDictionary(r => r.Id, r => r.Number);
        HashSet<int> seats = [.. facts.LivingRealms.Select(r => r.NumberOrNull("capital_site_id")).OfType<int>()];
        Places = [.. facts["site"].Select(s => (s.Number("cell_x"), s.Number("cell_y")))];
        Markers =
        [
            .. facts["site"].Select(s => new MapMarker(
                s.Number("site_id"), s.Number("cell_x"), s.Number("cell_y"),
                KindOf(s.Text("type"), s.Text("state"), seats.Contains(s.Number("site_id"))), _history.SiteType(s.Text("type")).Rank)),
        ];
    }

    /// <summary>Goes to the map of a year. The last one is what the tables of the world hold.</summary>
    /// <returns>Whether the land has other owners than before.</returns>
    public bool Show(Atlas atlas, Facts facts, int year)
    {
        if (_atlas == atlas && _year == year)
        {
            return false;
        }
        bool goesOn = _atlas == atlas && _year < year;
        int[] before = goesOn ? [] : [.. _owners];
        if (!goesOn)
        {
            Array.Clear(_owners);
            _marks.Clear();
        }
        (IEnumerable<(int Cell, int Owner)> land, IEnumerable<SiteMark> sites) = atlas.Changes(goesOn ? _year : -1, year);
        bool isChanged = false;
        bool hasNewSites = !goesOn;
        foreach ((int cell, int owner) in land)
        {
            _owners[cell] = owner;
            isChanged = true;
        }
        foreach (SiteMark mark in sites)
        {
            _marks[mark.SiteId] = mark;
            hasNewSites = true;
        }
        (_atlas, _year) = (atlas, year);
        if (hasNewSites)
        {
            Markers =
            [
                .. _marks.Values.Select(m => (Mark: m, Site: facts.Get("site", m.SiteId))).Select(s => new MapMarker(
                    s.Mark.SiteId, s.Site.Number("cell_x"), s.Site.Number("cell_y"),
                    KindOf(s.Mark.Type, s.Mark.State, s.Mark.IsSeat), _history.SiteType(s.Mark.Type).Rank)),
            ];
        }
        isChanged = goesOn ? isChanged : !before.AsSpan().SequenceEqual(_owners);
        if (isChanged)
        {
            _realms = null;
        }
        return isChanged;
    }

    /// <summary>Counts from the borders inwards.</summary>
    private RealmMark[] FindRealms()
    {
        // Plain loops, as this runs for every new border while the years go by.
        var isReached = new bool[_owners.Length];
        var queue = new Queue<int>();
        Span<int> steps = [-1, 1, -Size, Size];
        for (int cell = 0; cell < _owners.Length; cell++)
        {
            int owner = _owners[cell];
            int x = cell % Size;
            if (owner != 0 && (x == 0 || x == Size - 1 || cell < Size || cell >= _owners.Length - Size
                || _owners[cell - 1] != owner || _owners[cell + 1] != owner || _owners[cell - Size] != owner || _owners[cell + Size] != owner))
            {
                isReached[cell] = true;
                queue.Enqueue(cell);
            }
        }
        var found = new Dictionary<int, (int Cell, int Cells)>();
        while (queue.TryDequeue(out int cell))
        {
            // The last cell of a realm that is reached is the deepest.
            found[_owners[cell]] = (cell, found.GetValueOrDefault(_owners[cell]).Cells + 1);
            int x = cell % Size;
            if (x == 0 || x == Size - 1 || cell < Size || cell >= _owners.Length - Size)
            {
                continue; // what lies beside the edge of the map is reached from elsewhere
            }
            foreach (int step in steps)
            {
                int next = cell + step;
                if (!isReached[next] && _owners[next] == _owners[cell])
                {
                    isReached[next] = true;
                    queue.Enqueue(next);
                }
            }
        }
        return [.. found.Select(f => new RealmMark(f.Key, f.Value.Cell % Size, f.Value.Cell / Size, f.Value.Cells)).OrderByDescending(r => r.Cells).ThenBy(r => r.Id)];
    }

    /// <summary>Width and height in cells.</summary>
    public int Size { get; }

    /// <summary>Row by row.</summary>
    public IReadOnlyList<GridCell> Cells { get; }

    public WorldDefinitions Land { get; }

    /// <summary>The sites that stand. It is another list only after one of them changed.</summary>
    public IReadOnlyList<MapMarker> Markers { get; private set; }

    /// <summary>Where any site ever stood, in whatever year is shown.</summary>
    public IReadOnlyList<(int X, int Y)> Places { get; private set; }

    /// <summary>
    /// Each realm with land, the largest first. Its place is as far from the border as it gets, and there the most room for its name is.
    /// </summary>
    public IReadOnlyList<RealmMark> Realms => _realms ??= FindRealms();

    public bool Contains(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size;

    /// <summary>The realm that owns a cell, or 0.</summary>
    public int OwnerOf(int cell) => _owners[cell];

    /// <summary>The place of a realm in the list of realms, for its colour.</summary>
    public int NumberOf(int realm) => _realmNumbers[realm];

    public Water WaterOf(int cell) => Land.Biomes[Cells[cell].BiomeId].Key switch
    {
        "biome.ocean" => Water.Ocean,
        "biome.lake" => Water.Lake,
        _ => Water.Land,
    };

    private static MarkerKind KindOf(string type, string state, bool isSeat) => (type, state) switch
    {
        ("site.lair", "state.occupied") => MarkerKind.Lair,
        ("site.lair", _) => MarkerKind.EmptyLair,
        (_, "state.ruined") => MarkerKind.Ruin,
        _ => isSeat ? MarkerKind.Seat : MarkerKind.Town,
    };
}
