using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The economy, once a year. Sites work the land around them. Supply and demand
/// set a price for each good in each realm. Realms trade what one has and another
/// lacks, and pay for their armies and their courts.
/// </summary>
internal sealed class Economy : Chapter
{
    private const int MaxRoutes = 3;

    /// <summary>A realm is told to be broke, taxed or building at most this often, in years.</summary>
    private const int YearsBetweenNews = 10;

    private readonly Good[] _goods;

    /// <summary>For each cell with deposits of goods: the index of the good, and how much there is.</summary>
    private readonly ILookup<int, (int Good, int Abundance)> _deposits;

    private readonly Dictionary<Site, int[]> _land = [];

    public Economy(Chronicle story)
        : base(story)
    {
        _goods = Rules.Economy.Goods;
        _deposits = (
            from deposit in State.Map.Deposits
            let good = Array.FindIndex(_goods, g => g.Key == deposit.ResourceKey)
            where good >= 0
            select (Cell: deposit.Y * State.Map.Size + deposit.X, good, deposit.Abundance))
            .ToLookup(d => d.Cell, d => (d.good, d.Abundance));
    }

    /// <summary>Those of the records that are open. There are few of them, while the records grow with every century.</summary>
    private List<TradeRoute> OpenRoutes { get; } = [];

    /// <summary>A thief at court takes a share of the year's income. The books show it at the end of the year.</summary>
    public static int Skim(Realm realm, int permille)
    {
        int amount = Math.Max(1, realm.Income * permille / 1000);
        realm.Skimmed += amount;
        return amount;
    }

    public static void Plunder(Realm realm, int amount) => realm.Treasury += amount;

    /// <summary>The swords a full treasury can hire for a war.</summary>
    public int WarChestOf(Realm realm) => Math.Clamp(realm.Treasury / 40, 0, Story.ArmyOf(realm) / 2);

    public bool AreTrading(Realm a, Realm b) =>
        OpenRoutes.Any(r => (r.From == a && r.To == b) || (r.From == b && r.To == a));

    /// <summary>The end of the last trade between two realms, if it ended.</summary>
    public HistoryEvent? EndOfTrade(Realm a, Realm b) =>
        Records.TradeRoutes.Where(r => r.Involves(a) && r.Involves(b)).MaxBy(r => r.ClosedEvent?.Order ?? -1)?.ClosedEvent;

    /// <summary>A site of the other realm that makes a good this one lacks badly.</summary>
    public Site? Coveted(Realm realm, Realm other)
    {
        int[] lacking = [.. Enumerable.Range(0, _goods.Length).Where(g =>
            !_goods[g].IsFood && realm.Market[g].Price >= 2 * _goods[g].Value && realm.Market[g].Demand > 0)];
        if (lacking.Length == 0)
        {
            return null;
        }
        Site? best = null;
        int bestValue = 99; // less is not worth a war
        (int harvest, int mining) = SkillOf(other);
        foreach (Site site in Story.SitesOf(other))
        {
            if (site.IsCapital)
            {
                continue;
            }
            int[] output = OutputOf(site, harvest, mining);
            foreach (int good in lacking)
            {
                int value = output[good] * _goods[good].Value;
                if (value > bestValue)
                {
                    bestValue = value;
                    best = site;
                }
            }
        }
        return best;
    }

    /// <summary>The first market and treasury of a realm.</summary>
    public void Enrol(Realm realm)
    {
        UpdateMarket(realm);
        CountMoney(realm);
        realm.Treasury = realm.Income * 3;
    }

    public void SetUp()
    {
        foreach (Realm realm in State.LivingRealms)
        {
            Enrol(realm);
            WriteBooks(realm);
        }
    }

    public void EndYear()
    {
        Realm[] realms = Story.LivingRealms;
        foreach (Realm realm in realms)
        {
            UpdateMarket(realm);
        }
        ReviewRoutes();
        OpenNewRoutes(realms);
        foreach (Realm realm in realms)
        {
            UpdateMarket(realm);
            CountMoney(realm);
            realm.Treasury += realm.Income - realm.Expenses - realm.Skimmed;
            realm.Skimmed = 0;
            Balance(realm);
            Build(realm);
            WriteBooks(realm);
        }
        foreach (TradeRoute route in OpenRoutes.Where(r => r.Volume > 0))
        {
            Chronicle.AddWealth(route.Source, 2);
            Chronicle.AddWealth(route.Market, 2);
        }
    }

    /// <summary>The last markets, and what each site makes.</summary>
    public void Finish()
    {
        foreach (Realm realm in State.LivingRealms)
        {
            UpdateMarket(realm);
            Records.Markets.AddRange(
                from pair in _goods.Zip(realm.Market, (good, market) => (good, market))
                where pair.market.Supply != 0 || pair.market.Demand != 0
                select new MarketPrice(realm, pair.good.Key, pair.market.Supply, pair.market.Demand, pair.market.Price));
        }
        foreach (Site site in State.Sites)
        {
            Records.SiteOutputs.AddRange(
                from pair in _goods.Zip(OutputOf(site), (good, amount) => (good, amount))
                where pair.amount > 0
                select new SiteOutput(site, pair.good.Key, pair.amount));
        }
    }

    // Markets.

    /// <summary>Whether a good lies in the ground within reach of a site.</summary>
    public bool LiesNear(Site site, string good) => Array.FindIndex(_goods, g => g.Key == good) is >= 0 and var index && LandOf(site)[index] > 0;

    public bool HasInMarket(Realm realm, string good) => Array.FindIndex(_goods, g => g.Key == good) is >= 0 and var index && realm.Market[index].Supply > 0;

    /// <summary>A site lives off its land in another way now.</summary>
    public void ForgetLand(Site site) => _land.Remove(site);

    /// <summary>
    /// What the land within reach of a site holds of each good. For food it is the fertility, or what
    /// its people win from it in their own way.
    /// </summary>
    private int[] LandOf(Site site)
    {
        if (_land.TryGetValue(site, out int[]? land))
        {
            return land;
        }
        land = new int[_goods.Length];
        int food = Array.FindIndex(_goods, g => g.IsFood);
        int reach = Rules.Economy.Reach;
        WorldMap map = State.Map;
        foreach (int cell in Story.CellsAround(site, reach))
        {
            if (site.SquaredDistanceTo(cell % map.Size, cell / map.Size) > reach * reach)
            {
                continue;
            }
            if (map.Water[cell] == Water.Land)
            {
                land[food] += map.Fertility[cell];
            }
            foreach ((int good, int abundance) in _deposits[cell])
            {
                land[good] += abundance;
            }
        }
        if (site.Livelihood is { } way)
        {
            int cells = Story.CellsAround(site, reach).Count(c => site.SquaredDistanceTo(c % map.Size, c / map.Size) <= reach * reach);
            land[food] = Math.Max(land[food], cells * Story.Livelihoods.YieldOf(site, way) / 2);
        }
        return _land[site] = land;
    }

    /// <summary>What a site makes in a year of each good.</summary>
    private int[] OutputOf(Site site)
    {
        (int harvest, int mining) = site.Owner is { } owner ? SkillOf(owner) : (0, 0);
        return OutputOf(site, harvest, mining);
    }

    /// <summary>What a realm gets out of its fields and its mines, in percent.</summary>
    private (int Harvest, int Mining) SkillOf(Realm realm) =>
        (100 + Chronicle.BonusOf(realm, "food") - Story.Disasters.DroughtCutOf(realm), 100 + Chronicle.BonusOf(realm, "mine"));

    /// <summary>The same, for many sites of one realm.</summary>
    private int[] OutputOf(Site site, int harvest, int mining)
    {
        int[] output = new int[_goods.Length];
        int labour = Math.Min(site.TotalPopulation / 20, 100);
        if (site.Owner is null || site.IsRuined || site.IsLair || labour <= 0)
        {
            return output;
        }
        int[] land = LandOf(site);
        int dig = site.Type == "site.mine_hall" ? Rules.Economy.MineHallFactor : 1;
        for (int g = 0; g < _goods.Length; g++)
        {
            int amount = _goods[g].IsFood
                ? land[g] * labour * harvest / 6000
                : land[g] * labour * dig * mining / Math.Max(1, _goods[g].Yield) / 10_000;
            output[g] = Math.Max(0, amount);
        }
        return output;
    }

    private static int DemandFor(Realm realm, Good good, int people)
    {
        int demand = people * good.Demand / 1000;
        return good.Taste == "none" ? demand : demand * (50 + realm.ValueOf(good.Taste)) / 100;
    }

    /// <summary>Supply, demand and price of every good in a realm.</summary>
    private void UpdateMarket(Realm realm)
    {
        int[] made = new int[_goods.Length];
        realm.People = 0;
        (int harvest, int mining) = SkillOf(realm);
        foreach (Site site in Story.SitesOf(realm))
        {
            realm.People += site.TotalPopulation;
            int[] output = OutputOf(site, harvest, mining);
            for (int g = 0; g < made.Length; g++)
            {
                made[g] += output[g];
            }
        }
        realm.Market = [.. _goods.Select((good, g) =>
            new GoodMarket { Made = made[g], Supply = made[g], Demand = DemandFor(realm, good, realm.People) })];
        foreach (TradeRoute route in OpenRoutes)
        {
            if (route.From == realm)
            {
                realm.Market[route.Good].Supply -= route.Volume;
            }
            else if (route.To == realm)
            {
                realm.Market[route.Good].Supply += route.Volume;
            }
        }
        for (int g = 0; g < _goods.Length; g++)
        {
            GoodMarket market = realm.Market[g];
            int value = _goods[g].Value;
            market.Supply = Math.Max(0, market.Supply);
            market.Price = Math.Clamp(value * (market.Demand + 5) / (market.Supply + 5), Math.Max(1, value / 4), value * 4);
        }
    }

    // The treasury.

    /// <summary>The income and the costs of the year.</summary>
    private void CountMoney(Realm realm)
    {
        int taxes = Story.SitesOf(realm).Sum(s => s.TotalPopulation * (s.Wealth + 20) / 2000);
        int share = 0;
        for (int g = 0; g < _goods.Length; g++)
        {
            share += _goods[g].IsFood ? 0 : realm.Market[g].Made * _goods[g].Value / 40;
        }
        int tolls = OpenRoutes.Where(r => r.Involves(realm)).Sum(r => r.Volume * _goods[r.Good].Value / 10);
        taxes = taxes * (100 + Chronicle.BonusOf(realm, "tax")) / 100;
        tolls = tolls * (100 + Chronicle.BonusOf(realm, "trade")) / 100;
        int income = taxes + share + tolls;
        if (Offices.HolderOf(realm, Offices.Steward) is { } steward)
        {
            income += income * steward.Traits["skill_rule"] / 500;
        }
        int upkeep = Story.War.InWar(realm) || Story.War.HasRebellion(realm) ? 16 : 6;
        if (realm.YearsBroke > 0)
        {
            upkeep /= 2; // soldiers without pay drift home
        }
        realm.Taxes = taxes;
        realm.Income = income;
        realm.Expenses = Story.ArmyOf(realm) * upkeep + 25 * Offices.All.Count;
    }

    private void WriteBooks(Realm realm) =>
        Records.Books.Add(new RealmBooks(realm, Year, realm.Treasury, realm.Income, realm.Expenses, realm.People));

    /// <summary>The treasury runs dry, or fills again.</summary>
    private void Balance(Realm realm)
    {
        if (realm.Treasury >= 0)
        {
            if (realm.YearsBroke > 0 && realm.Treasury >= realm.Expenses)
            {
                realm.YearsBroke = 0;
                // Only news if the fall was news too.
                if (realm.BrokeEvent is not null)
                {
                    Tell("event.treasury_restored", 40, [("civ", realm)], causes: [realm.BrokeEvent], site: realm.Capital);
                }
            }
            return;
        }
        realm.Treasury = 0;
        realm.YearsBroke++;
        if (realm.YearsBroke == 1)
        {
            realm.BrokeEvent = null;
            if (Year - realm.LastEmptyYear >= YearsBetweenNews)
            {
                realm.LastEmptyYear = Year;
                realm.BrokeEvent = Tell("event.treasury_empty", 45, [("civ", realm)], site: realm.Capital);
            }
        }
        else if (Year - realm.LastTaxRise >= YearsBetweenNews && realm.Dice.ChancePermille(500))
        {
            RaiseTaxes(realm);
        }
    }

    private void RaiseTaxes(Realm realm)
    {
        realm.LastTaxRise = Year;
        bool hasRuler = realm.Ruler.IsAlive;
        HistoryEvent taxes = Tell("event.taxes_raised", 40,
            hasRuler ? [("civ", realm), ("ruler", Regents.VoiceOf(realm))] : [("civ", realm)],
            hasRuler ? null : [("variant", "no_ruler")], [realm.BrokeEvent], realm.Capital);
        foreach (Site site in Story.SitesOf(realm))
        {
            Chronicle.AddWealth(site, -6);
            Chronicle.AddPeople(site, -site.TotalPopulation / 50);
        }
        realm.Treasury = realm.Taxes;
        Story.Occupations.OnTaxesRaised(realm, taxes);
    }

    /// <summary>A full treasury is spent on stone.</summary>
    private void Build(Realm realm)
    {
        if (realm.Treasury < Math.Max(realm.Income * 6, 1500) || Year - realm.LastWorks < YearsBetweenNews
            || !realm.Dice.ChancePermille(300))
        {
            return;
        }
        realm.LastWorks = Year;
        string work = realm.Dice.Pick<string>(["work.walls", "work.temple", "work.road", "work.hall"]);
        realm.Treasury /= 2;
        Site site = realm.Capital;
        Chronicle.AddWealth(site, 6);
        bool hasRuler = realm.Ruler.IsAlive;
        Tell("event.works_built", 40,
            hasRuler ? [("civ", realm), ("site", site), ("ruler", Regents.VoiceOf(realm))] : [("civ", realm), ("site", site)],
            hasRuler ? [("work_key", work)] : [("work_key", work), ("variant", "no_ruler")], site: site);
        if (work == "work.temple")
        {
            Religion.OnTemple(realm);
        }
    }

    // Trade.

    /// <summary>What one realm can spare of a good and the other lacks.</summary>
    /// <param name="current">What goes from one to the other already.</param>
    private static int VolumeBetween(Realm from, Realm to, int good, int current)
    {
        GoodMarket seller = from.Market[good];
        GoodMarket buyer = to.Market[good];
        int spare = seller.Supply + current - seller.Demand;
        int need = buyer.Demand - (buyer.Supply - current);
        return Math.Max(0, Math.Min(spare, need));
    }

    /// <summary>Routes carry as much as is needed, or close.</summary>
    private void ReviewRoutes()
    {
        foreach (TradeRoute route in OpenRoutes.ToArray())
        {
            if (ReasonToClose(route) is { } reason)
            {
                Close(route, reason);
                continue;
            }
            route.Volume = VolumeBetween(route.From, route.To, route.Good, route.Volume);
            route.IdleYears = route.Volume == 0 ? route.IdleYears + 1 : 0;
            if (route.IdleYears >= 3)
            {
                Close(route, "cause.no_profit");
                continue;
            }
            // Partners come to think better of each other.
            Story.ShiftStanding(route.From, route.To, 2);
            if (Story.RelationOf(route.From, route.To) is { Usual: < 30 } relation)
            {
                relation.Usual++;
            }
        }
    }

    /// <summary>What a disaster or a beast took at the end of the year ends the trade that went there.</summary>
    public void CloseLostRoutes()
    {
        foreach (TradeRoute route in OpenRoutes.ToArray())
        {
            if (ReasonToClose(route) is "cause.realm_fell" or "cause.site_lost")
            {
                Close(route, ReasonToClose(route)!);
            }
        }
    }

    private string? ReasonToClose(TradeRoute route)
    {
        if (route.From.IsFallen || route.To.IsFallen)
        {
            return "cause.realm_fell";
        }
        if (Story.War.AreAtWar(route.From, route.To))
        {
            return "cause.war";
        }
        if (Story.StandingOf(route.From, route.To) < -30)
        {
            return "cause.hostility";
        }
        return route.Source.Owner != route.From || route.Market.Owner != route.To ? "cause.site_lost" : null;
    }

    private void Close(TradeRoute route, string reason)
    {
        route.ClosedEvent = Tell("event.trade_route_closed", reason == "cause.no_profit" ? 35 : 45,
            [("from", route.From), ("civ", route.To), ("site", route.Source)],
            [("good_key", route.GoodKey), ("cause_key", reason)],
            [route.OpenedEvent, route.From.EndedEvent, route.To.EndedEvent], route.Source);
        route.EndYear = Year;
        OpenRoutes.Remove(route);
    }

    /// <summary>Each pair of realms may begin to trade the good with the most profit.</summary>
    private void OpenNewRoutes(Realm[] realms)
    {
        int farthest = State.Map.Size / 2;
        foreach (Realm from in realms)
        {
            foreach (Realm to in realms)
            {
                if (from == to || Story.War.AreAtWar(from, to) || Story.StandingOf(from, to) < -25
                    || OpenRoutes.Count(r => r.Involves(from)) >= MaxRoutes || OpenRoutes.Count(r => r.Involves(to)) >= MaxRoutes)
                {
                    continue;
                }
                bool isNear = Story.AreNeighbours(from, to);
                if (!isNear && from.Capital.SquaredDistanceTo(to.Capital) > farthest * farthest)
                {
                    continue;
                }
                (int Good, int Volume)? best = null;
                int bestGain = 59; // less is not worth the way
                for (int g = 0; g < _goods.Length; g++)
                {
                    if ((_goods[g].IsFood && !isNear) // bread does not travel far
                        || from.Market[g].Made <= 0 || OpenRoutes.Any(r => r.Good == g && r.From == from && r.To == to))
                    {
                        continue;
                    }
                    int volume = VolumeBetween(from, to, g, 0);
                    int gain = volume * (to.Market[g].Price - from.Market[g].Price);
                    if (volume >= 3 && gain > bestGain)
                    {
                        bestGain = gain;
                        best = (g, volume);
                    }
                }
                if (best is var (good, load) && from.Dice.ChancePermille(250))
                {
                    Open(from, to, good, load);
                }
            }
        }
    }

    private void Open(Realm from, Realm to, int good, int volume)
    {
        if (Chronicle.Nearest(Story.SitesOf(from).Where(s => OutputOf(s)[good] > 0), to.Capital) is not { } source
            || Chronicle.Nearest(Story.SitesOf(to), source) is not { } market)
        {
            return;
        }
        string key = _goods[good].Key;
        var who = new List<(string, Subject)> { ("from", from), ("civ", to), ("site", source), ("market", market) };
        var details = new List<(string, DbValue)> { ("good_key", key) };
        if (Offices.HolderOf(from, Offices.Steward) is { } steward)
        {
            who.Add(("figure", steward));
            details.Add(("variant", "steward"));
            steward.Renown += 5;
        }
        HistoryEvent opening = Tell("event.trade_route_opened", 45, [.. who], [.. details], site: source);
        var route = new TradeRoute(Records.TradeRoutes.Count + 1, from, to, source, market, good, key, volume, Year, opening);
        Records.TradeRoutes.Add(route);
        OpenRoutes.Add(route);
        Story.ShiftStanding(from, to, 5);
    }
}
