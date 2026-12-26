using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;

namespace HistoryGen.Core.History;

/// <summary>
/// Picks where realms begin and how far they reach. Capitals go to the best land
/// of each race, some distance apart. Territory then spreads from each capital
/// until its budget is spent, so some of the land stays wild.
/// </summary>
internal static class RealmPlacement
{
    /// <summary>How many of the best cells are kept, and how many of those a capital is drawn from.</summary>
    private const int Shortlist = 16;
    private const int DrawFrom = 8;

    private sealed record Seat(Race Race, int Cell, bool IsFallen);

    public static void PlaceRealms(HistoryState state, LandFacts land)
    {
        List<Seat> seats = PickSeats(state, land);
        Pcg32 rng = state.Stream("realms");
        foreach (Seat seat in seats)
        {
            var values = new Dictionary<string, int>();
            foreach ((string key, int value) in seat.Race.Values.OrderBy(v => v.Key, StringComparer.Ordinal))
            {
                values[key] = Math.Clamp(value + rng.Range(-15, 15), 0, 100);
            }
            Name name = state.Names.Pick("entity", rng, "place", seat.Race.Language, "realm");
            var realm = new Realm(state.Entities.Count + 1, seat.Race, name, seat.Cell)
            {
                IsFallen = seat.IsFallen,
                Values = values,
            };
            state.Entities.Add(realm);
            (seat.IsFallen ? state.FallenRealms : state.LivingRealms).Add(realm);
        }
    }

    /// <summary>
    /// A weighted flood fill from every living capital at once. Land the race likes
    /// is cheap, slopes are dear, and nobody crosses water. Equal costs go to the
    /// lower cell, then to the lower realm.
    /// </summary>
    public static void GrowTerritories(HistoryState state, LandFacts land)
    {
        WorldMap map = state.Map;
        List<Realm> realms = state.LivingRealms;
        int[] budgets = [.. realms.Select(r => map.Size * 3 * (50 + r.Race.Expansion) / 100 * 10)];
        int[][] biomeCosts = [.. realms.Select(r => BiomeCosts(map, land, r.Race))];
        var cheapest = new int[map.CellCount];
        Array.Fill(cheapest, int.MaxValue);

        // The order of the queue is one number: cost, then cell, then realm.
        var open = new PriorityQueue<(int Cost, int Cell, int Realm), long>();
        void Enqueue(int cost, int cell, int realm) =>
            open.Enqueue((cost, cell, realm), ((long)cost << 26) | ((long)cell << 5) | (long)realm);

        for (int k = 0; k < realms.Count; k++)
        {
            cheapest[realms[k].Seat] = 0;
            Enqueue(0, realms[k].Seat, k);
        }
        while (open.TryDequeue(out (int Cost, int Cell, int Realm) from, out _))
        {
            if (state.Territory[from.Cell] != 0)
            {
                continue;
            }
            state.Territory[from.Cell] = realms[from.Realm].Id;
            foreach (int direction in WorldMap.AllDirections)
            {
                int next = map.Neighbour(from.Cell, direction);
                if (next < 0 || state.Territory[next] != 0 || map.Water[next] != Water.Land)
                {
                    continue;
                }
                int step = biomeCosts[from.Realm][map.Biome[next]];
                if (direction % 2 == 1)
                {
                    step = step * 14 / 10; // diagonal
                }
                step += Math.Abs(map.Elevation[next] - map.Elevation[from.Cell]) / 6;
                int cost = from.Cost + step;
                if (cost <= budgets[from.Realm] && cost < cheapest[next])
                {
                    cheapest[next] = cost;
                    Enqueue(cost, next, from.Realm);
                }
            }
        }
    }

    /// <summary>For each pair of realms that touch, lower id first, how many cell edges they share.</summary>
    public static Dictionary<(int A, int B), int> SharedBorders(HistoryState state)
    {
        int[] territory = state.Territory;
        int size = state.Map.Size;
        var borders = new Dictionary<(int, int), int>();
        (int A, int B) last = default;
        int run = 0;
        void Count(int a, int b)
        {
            if (a == 0 || b == 0)
            {
                return;
            }
            // A border goes on for a while, so only a new pair is looked up.
            if (Math.Min(a, b) != last.A || Math.Max(a, b) != last.B)
            {
                Note();
                last = (Math.Min(a, b), Math.Max(a, b));
            }
            run++;
        }
        void Note()
        {
            if (run > 0)
            {
                borders[last] = borders.GetValueOrDefault(last) + run;
            }
            run = 0;
        }

        for (int y = 0; y < size; y++)
        {
            for (int i = y * size; i < (y + 1) * size; i++)
            {
                // Most cells lie inside a realm, so this is all that happens for them.
                int own = territory[i];
                if (i + 1 < (y + 1) * size && territory[i + 1] != own)
                {
                    Count(own, territory[i + 1]);
                }
                if (y + 1 < size && territory[i + size] != own)
                {
                    Count(own, territory[i + size]);
                }
            }
        }
        Note();
        return borders;
    }

    /// <summary>The whole part of the square root, without decimals that could differ between computers.</summary>
    public static int SquareRoot(int n)
    {
        if (n <= 0)
        {
            return 0;
        }
        int x = n;
        int y = (x + 1) / 2;
        while (y < x)
        {
            x = y;
            y = (x + n / x) / 2;
        }
        return x;
    }

    private static int[] BiomeCosts(WorldMap map, LandFacts land, Race race) =>
    [
        .. map.Definitions.Biomes.Select(b => land.Preference(race, b.Id)).Select(preference =>
            100 + (100 - preference) * 2 / 3 + (preference == 0 ? 150 : 0)),
    ];

    /// <summary>The living realms first, then the fallen ones.</summary>
    private static List<Seat> PickSeats(HistoryState state, LandFacts land)
    {
        Pcg32 rng = state.Stream("civ_place");
        int living = rng.Range(state.Scale.LivingRealms);
        int fallen = rng.Range(state.Scale.FallenRealms);
        IReadOnlyList<Race> races = state.Definitions.Races;
        int cells = state.Map.CellCount;
        int[][] scores = [.. races.Select(r => Enumerable.Range(0, cells).Select(i => land.Score(r, i)).ToArray())];

        List<int> order = OrderOfRaces(rng, races, living + fallen);
        int spacing = state.Map.Size * 62 / (100 * SquareRoot(living * 100) / 10);
        var seats = new List<Seat>();
        for (int k = 0; k < order.Count; k++)
        {
            bool isFallen = k >= living;
            // If this race finds no room, the others may try.
            foreach (int race in Enumerable.Range(0, races.Count).Prepend(order[k]))
            {
                int cell = PickCell(state.Map.Size, rng, scores[race], seats, spacing, isFallen);
                if (cell >= 0)
                {
                    seats.Add(new Seat(races[race], cell, isFallen));
                    break;
                }
            }
        }
        return seats;
    }

    /// <summary>Every race once, shuffled, and after that by weight.</summary>
    private static List<int> OrderOfRaces(Pcg32 rng, IReadOnlyList<Race> races, int count)
    {
        List<int> order = [.. Enumerable.Range(0, races.Count)];
        for (int k = order.Count - 1; k > 0; k--)
        {
            int j = rng.Index(k + 1);
            (order[k], order[j]) = (order[j], order[k]);
        }
        int totalWeight = races.Sum(r => r.Weight);
        while (order.Count < count)
        {
            int roll = rng.Index(totalWeight);
            int race = 0;
            while (roll >= races[race].Weight)
            {
                roll -= races[race].Weight;
                race++;
            }
            order.Add(race);
        }
        return order;
    }

    /// <summary>One of the best cells far enough from the other seats, or -1. The distance shrinks if there is no room.</summary>
    private static int PickCell(int size, Pcg32 rng, int[] scores, List<Seat> seats, int spacing, bool isFallen)
    {
        int margin = Math.Max(2, size / 32);
        int distance = isFallen ? spacing * 6 / 10 : spacing;
        for (int attempt = 0; attempt < 6; attempt++, distance = distance * 8 / 10)
        {
            int squared = distance * distance;
            var best = new List<(int Score, int Cell)>(Shortlist + 1);
            for (int y = margin; y < size - margin; y++)
            {
                for (int x = margin; x < size - margin; x++)
                {
                    int cell = y * size + x;
                    int score = scores[cell];
                    if (score <= 0 || (best.Count == Shortlist && score <= best[^1].Score) || IsTaken(x, y))
                    {
                        continue;
                    }
                    // Best first; of equal scores the earlier cell stays ahead.
                    int at = best.Count;
                    while (at > 0 && best[at - 1].Score < score)
                    {
                        at--;
                    }
                    best.Insert(at, (score, cell));
                    if (best.Count > Shortlist)
                    {
                        best.RemoveAt(Shortlist);
                    }
                }
            }
            if (best.Count > 0)
            {
                return best[rng.Index(Math.Min(best.Count, DrawFrom))].Cell;
            }

            bool IsTaken(int x, int y)
            {
                foreach (Seat seat in seats)
                {
                    int dx = seat.Cell % size - x;
                    int dy = seat.Cell / size - y;
                    // Fallen realms may lie closer together: they did not all stand at once.
                    if (dx * dx + dy * dy < (isFallen && seat.IsFallen ? squared * 49 / 100 : squared))
                    {
                        return true;
                    }
                }
                return false;
            }
        }
        return -1;
    }
}
