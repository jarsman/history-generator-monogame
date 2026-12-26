using System.Diagnostics.CodeAnalysis;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// What people do for a living. The better a realm wins its food, the more hands are free for other work. Those
/// hands find new knowledge (<see cref="Scholars"/>), and new knowledge gives new work. Where many of one
/// occupation live, they found a guild, which makes the realm better at what they do, and may refuse to work for a greedy ruler.
/// </summary>
internal sealed class Occupations : Chapter
{
    private readonly OccupationRules _rules;
    private readonly Occupation[] _all;
    private readonly Pcg32 _dice;
    private readonly List<Guild> _guilds = [];

    /// <summary>For each site one bit for each occupation: whether the land has what it takes. The land never changes.</summary>
    private readonly Dictionary<Site, long> _landFits = [];

    /// <summary>Those that someone in the world has taken up.</summary>
    private readonly HashSet<string> _begun = [];
    private bool _isReady;

    public Occupations(Chronicle story)
        : base(story)
    {
        _rules = Rules.Occupations;
        _all = _rules.Occupations;
        _dice = State.Stream("occupations");
    }

    private IEnumerable<Guild> Living => _guilds.Where(g => g.EndedEvent is null);

    public void SetUp()
    {
        foreach (Realm realm in State.LivingRealms)
        {
            Enrol(realm);
        }
        _isReady = true;
        foreach (Figure figure in Story.Living.Where(f => f.IsAlive && Story.IsAdult(f)))
        {
            Train(figure);
        }
    }

    /// <summary>A realm begins with all the work that its towns have a use for.</summary>
    public void Enrol(Realm realm)
    {
        for (int i = 0; i < _all.Length; i++)
        {
            // A new realm brings no work that nobody did where it came from.
            if (IsPossible(realm, i) && (realm.Parent is not Realm { Works.Count: > 0 } parent || parent.Works.ContainsKey(_all[i])))
            {
                Begin(realm, _all[i], State.FirstWorks.GetValueOrDefault(_all[i].Key));
            }
        }
        Count(realm);
    }

    /// <summary>How many in a realm do the kind of work that leads to a technology, and the occupation most of them have.</summary>
    public (int Workers, Occupation? Most) PractisersOf(Realm realm, Technology technology)
    {
        int workers = 0;
        int most = 0;
        Occupation? main = null;
        foreach (string key in technology.PractisedBy)
        {
            int index = _rules.IndexOf(key);
            int count = realm.Workers.Length == 0 ? 0 : realm.Workers[index];
            workers += count;
            (main, most) = count > most ? (_all[index], count) : (main, most);
        }
        return (workers, main);
    }

    /// <summary>What led to the first of an occupation in a realm, or in the world if the realm has always had it.</summary>
    public HistoryEvent? OriginOf(Realm realm, Occupation? occupation)
    {
        while (occupation is not null)
        {
            if ((realm.Works.GetValueOrDefault(occupation)?.Event ?? State.FirstWorks.GetValueOrDefault(occupation.Key)) is { } begun)
            {
                return begun;
            }
            occupation = occupation.From is { } from ? _all[_rules.IndexOf(from)] : null;
        }
        return null;
    }

    /// <summary>Someone without a great house learned the work of a parent, or one that many do where they live.</summary>
    public void Train(Figure figure, Occupation? chosen = null)
    {
        if (!_isReady || figure.Occupation is not null || figure.House is not null || Story.RaceOf(figure) is null)
        {
            return;
        }
        Pcg32 dice = State.Stream("training", figure.Id);
        Occupation? learned = chosen;
        if (learned is null && dice.ChancePermille(600))
        {
            learned = figure.Links.Find(l => l.Type == "link.parent" && l.Other.Occupation is not null)?.Other.Occupation;
        }
        if (learned is null && figure.Home is { Owner: { } realm } home && WorkersAt(home, realm) is var workers && workers.Sum() is > 0 and var total)
        {
            int roll = dice.Index(total);
            int index = 0;
            while (roll >= workers[index])
            {
                roll -= workers[index++];
            }
            learned = _all[index];
        }
        if (learned is not null)
        {
            figure.Occupation = learned;
            figure.Traits[learned.Trait] = Math.Min(100, figure.Traits[learned.Trait] + _rules.Training);
        }
    }

    public void EndYear()
    {
        foreach (Figure figure in Story.Living)
        {
            if (figure is { IsAlive: true, Occupation: null, House: null } && Story.IsAdult(figure))
            {
                Train(figure);
            }
        }
        foreach (Realm realm in Story.LivingRealms)
        {
            Count(realm);
            TakeUpNewWork(realm);
            GiveUpOldWork(realm);
            FoundGuild(realm);
        }
    }

    /// <summary>After all that a year does to towns and masters, every guild is put in order.</summary>
    public void ReviewGuilds()
    {
        foreach (Guild guild in Living.ToArray())
        {
            Review(guild);
        }
        foreach (Realm realm in Story.LivingRealms)
        {
            CountGuilds(realm);
        }
    }

    /// <summary>A guild may lay down its tools when the taxes rise. The ruler gives in, or has its master hanged.</summary>
    public void OnTaxesRaised(Realm realm, HistoryEvent taxes)
    {
        Figure ruler = Regents.VoiceOf(realm);
        if (!ruler.IsAlive || !Story.IsAdult(ruler)
            || Living.FirstOrDefault(g => g.Seat.Owner == realm && IsLed(g) && g.Head != ruler) is not { } guild
            || !_dice.ChancePermille(_rules.Guilds.StrikePermille))
        {
            return;
        }
        Figure master = guild.Head;
        bool isCrushed = ruler.Traits["cruelty"] + _dice.Range(0, 60) >= 90;
        HistoryEvent strike = Tell("event.guild_strike", 50, [("guild", guild), ("figure", master), ("civ", realm), ("ruler", ruler), ("site", guild.Seat)],
            [("variant", isCrushed ? "crushed" : "yielded"), ("work_key", guild.Work.Key)], [taxes, guild.FoundedEvent], guild.Seat);
        if (!isCrushed)
        {
            realm.Treasury -= Math.Min(realm.Treasury, realm.Taxes / 2);
            master.Renown += 20;
            return;
        }
        HistoryEvent death = Story.Kill(master, "event.executed", 55, [("civ", realm)], [("cause_key", "cause.strike")], [strike], guild.Seat);
        Chronicle.AddWealth(guild.Seat, -5);
        End(guild, "crushed", death);
    }

    /// <summary>The last count, for the books.</summary>
    public void Finish()
    {
        ReviewGuilds(); // a game may stop in the middle of a year
        foreach (Realm realm in State.LivingRealms)
        {
            // Towns won since the last count bring their own way to win food.
            foreach (Site site in Story.SitesOf(realm).Where(s => s.Livelihood is not null))
            {
                Occupation work = _all[FoodWorkOf(site.Livelihood!)];
                if (!realm.Works.ContainsKey(work))
                {
                    Begin(realm, work, State.FirstWorks.GetValueOrDefault(work.Key));
                }
            }
            Count(realm);
            foreach (WorkInRealm work in realm.Works.Values.Where(w => w.EndYear is null))
            {
                work.Workers = realm.Workers[Array.IndexOf(_all, work.Occupation)];
            }
            foreach (Site site in Story.SitesOf(realm))
            {
                int[] workers = WorkersAt(site, realm);
                Records.SiteWorkers.AddRange(Enumerable.Range(0, _all.Length).Where(i => workers[i] > 0).Select(i => new SiteWorkers(site, _all[i].Key, workers[i])));
            }
        }
    }

    // Hands.

    /// <summary>What decides how the hands of a realm are shared out, the same for all of its towns.</summary>
    /// <param name="Drawing">The occupations that draw hands, by index. Those who win food take the rest.</param>
    /// <param name="Pulls">How strongly each of them does.</param>
    /// <param name="FoodShare">How many of 100 hands win food in the smallest villages.</param>
    private sealed record Labour(int[] Drawing, int[] Pulls, int FoodShare);

    private Labour LabourOf(Realm realm)
    {
        var drawing = new List<int>();
        var pulls = new List<int>();
        for (int i = 0; i < _all.Length; i++)
        {
            Occupation occupation = _all[i];
            if (occupation.Livelihood is null && realm.Works.GetValueOrDefault(occupation) is { EndYear: null })
            {
                drawing.Add(i);
                pulls.Add(occupation.Weight * (occupation.Taste is { } taste ? 50 + realm.ValueOf(taste) : 100));
            }
        }
        return new Labour([.. drawing], [.. pulls], _rules.FoodShare - Chronicle.BonusOf(realm, "food") * _rules.FoodEase / 100);
    }

    private int[] WorkersAt(Site site, Realm realm)
    {
        var workers = new int[_all.Length];
        AddWorkers(workers, site, LabourOf(realm));
        return workers;
    }

    /// <summary>Adds how many do each kind of work in a site. Half of its people work.</summary>
    private void AddWorkers(int[] workers, Site site, Labour labour)
    {
        int people = site.TotalPopulation;
        int hands = people / 2;
        if (hands == 0)
        {
            return;
        }
        int share = labour.FoodShare - State.Definitions.SiteType(site.Type).Rank * _rules.RankEase;
        int free = hands * (100 - Math.Clamp(share, _rules.LeastFoodShare, 100)) / 100;
        long uses = FitsOf(site);
        int total = 0;
        for (int i = 0; i < labour.Drawing.Length; i++)
        {
            int work = labour.Drawing[i];
            if (people >= _all[work].LeastPeople && (uses & (1L << work)) != 0)
            {
                total += labour.Pulls[i];
            }
            else
            {
                uses &= ~(1L << work);
            }
        }
        int busy = 0;
        for (int i = 0; i < labour.Drawing.Length && total > 0; i++)
        {
            int work = labour.Drawing[i];
            if ((uses & (1L << work)) != 0)
            {
                int count = labour.Pulls[i] * free / total;
                workers[work] += count;
                busy += count;
            }
        }
        if (site.Livelihood is { } way)
        {
            workers[FoodWorkOf(way)] += hands - busy;
        }
    }

    private int FoodWorkOf(Livelihood way) => Array.FindIndex(_all, o => o.Livelihood == way.Key);

    private void Count(Realm realm)
    {
        var workers = new int[_all.Length];
        Labour labour = LabourOf(realm);
        foreach (Site site in Story.SitesOf(realm))
        {
            AddWorkers(workers, site, labour);
        }
        realm.Workers = workers;
        realm.FreeHands = 0;
        for (int i = 0; i < workers.Length; i++)
        {
            realm.FreeHands += _all[i].Livelihood is null ? workers[i] : 0;
        }
    }

    private bool HasUseFor(Site site, int occupation) =>
        site.TotalPopulation >= _all[occupation].LeastPeople && (FitsOf(site) & (1L << occupation)) != 0;

    private long FitsOf(Site site)
    {
        if (!_landFits.TryGetValue(site, out long fits))
        {
            bool isByWater = Story.Land.NearRiver[Story.CellOf(site)] || Story.CellsAround(site, Rules.Economy.Reach).Any(c => State.Map.Water[c] != Water.Land);
            for (int i = 0; i < _all.Length; i++)
            {
                Occupation work = _all[i];
                bool isFit = (!work.Water || isByWater) && (!work.Dig || Array.Exists(work.Goods!, g => Story.Economy.LiesNear(site, g)));
                fits |= isFit ? 1L << i : 0;
            }
            _landFits[site] = fits;
        }
        return fits;
    }

    /// <summary>Whether people of a site would do this work: to win their food, or because they have a use for it.</summary>
    private bool WouldDo(Site site, int occupation) =>
        _all[occupation].Livelihood is { } way ? site.Livelihood?.Key == way : HasUseFor(site, occupation);

    // New work and old.

    /// <summary>The realm knows enough, has the goods, and has a place that needs it.</summary>
    private bool IsPossible(Realm realm, int index) => _all[index] is var occupation
        && (occupation.Tech is not { } tech || realm.Technologies.Contains(tech))
        && (occupation.Goods is not { } goods || occupation.Dig || Array.Exists(goods, g => Story.Economy.HasInMarket(realm, g)))
        && !(occupation.Until is { } until && IsPossible(realm, _rules.IndexOf(until)))
        && Array.Exists(Story.SitesOf(realm), s => WouldDo(s, index));

    private void Begin(Realm realm, Occupation occupation, HistoryEvent? why)
    {
        _begun.Add(occupation.Key);
        Records.Works.Add(realm.Works[occupation] = new WorkInRealm(realm, occupation, Year, why));
    }

    private void TakeUpNewWork(Realm realm)
    {
        for (int i = 0; i < _all.Length; i++)
        {
            Occupation occupation = _all[i];
            if (realm.Works.ContainsKey(occupation) || !IsPossible(realm, i)
                || (occupation.Livelihood is null && !_dice.ChancePermille(_rules.BeginPermille))) // food cannot wait
            {
                continue;
            }
            int index = i;
            Site site = Chronicle.Largest(Story.SitesOf(realm).Where(s => WouldDo(s, index)))!;
            HistoryEvent? learned = occupation.Tech is { } tech ? Records.Technologies.Find(t => t.Realm == realm && t.Key == tech)?.Event : null;
            HistoryEvent? before = occupation.From is { } from ? OriginOf(realm, _all[_rules.IndexOf(from)]) : null;
            before ??= State.FirstWorks.GetValueOrDefault(occupation.Key);
            (string, DbValue)[] details = [("work_key", occupation.Key), ("worker_key", "worker." + occupation.ShortKey)];
            HistoryEvent beginning;
            if (_begun.Contains(occupation.Key))
            {
                beginning = Tell("event.work_taken_up", 30, [("civ", realm), ("site", site)], details, [learned, before], site);
            }
            else
            {
                int maturity = realm.Race.MaturityAge;
                Figure pioneer = Story.AddPerson(realm, _dice.Range(maturity + 5, maturity + 25), site);
                pioneer.Renown += 20;
                Learn(pioneer, occupation);
                beginning = Tell("event.first_worker", 45, [("figure", pioneer), ("civ", realm), ("site", site)],
                    [.. details, ("about_key", occupation.Key + "_about")], [learned, before], site);
            }
            Begin(realm, occupation, beginning);
        }
    }

    /// <summary>Someone takes up a certain occupation, whatever they learned when they were young.</summary>
    private void Learn(Figure figure, Occupation occupation)
    {
        figure.Occupation = null;
        Train(figure, occupation);
    }

    /// <summary>Nobody needs a flint knapper where there are smiths.</summary>
    private void GiveUpOldWork(Realm realm)
    {
        foreach (WorkInRealm work in realm.Works.Values.Where(w => w.EndYear is null && w.Occupation.Until is not null).ToArray())
        {
            Occupation next = _all[_rules.IndexOf(work.Occupation.Until!)];
            if (realm.Works.GetValueOrDefault(next) is not { EndYear: null } successor || !_dice.ChancePermille(_rules.FadePermille))
            {
                continue;
            }
            work.EndYear = Year;
            Tell("event.work_given_up", 40, [("civ", realm)], [("work_key", work.Occupation.Key), ("new_work_key", next.Key)], [successor.Event, work.Event], realm.Capital);
        }
    }

    // Guilds.

    private bool IsLed(Guild guild) => CanLead(guild.Head, guild.Seat);

    /// <summary>An office at court is no hindrance: the master of the masons may well be the steward too.</summary>
    private bool CanLead(Figure figure, Site seat) => figure.IsAlive && IsLive(figure.Realm) && figure.Realm == seat.Owner && figure.IsAtHome
        && !IsRuler(figure) && !figure.IsHandless && !Story.War.IsRebel(figure);

    private int WorkersOf(Occupation occupation, Site site) => site.Owner is { } realm ? WorkersAt(site, realm)[Array.IndexOf(_all, occupation)] : 0;

    private void FoundGuild(Realm realm)
    {
        Guild[] own = [.. Living.Where(g => g.Seat.Owner == realm)];
        if (own.Length >= _rules.Guilds.Most || !_dice.ChancePermille(_rules.Guilds.FoundPermille))
        {
            return;
        }
        (Site Site, Occupation Work)[] chances =
        [
            .. from site in Story.SitesOf(realm)
               let workers = WorkersAt(site, realm)
               from i in Enumerable.Range(0, _all.Length)
               where _all[i].Guild && workers[i] >= _rules.Guilds.LeastWorkers && !Array.Exists(own, g => g.Work == _all[i])
                   // A town never has the same guild twice, not even one after another.
                   && !_guilds.Exists(g => g.Seat == site && g.Work == _all[i])
               select (site, _all[i]),
        ];
        if (chances.Length == 0)
        {
            return;
        }
        (Site seat, Occupation work) = _dice.Pick(chances);
        Figure master = MasterFor(work, seat, realm);
        var guild = new Guild(State.Entities.Count + 1, work, seat, master);
        State.Entities.Add(guild);
        _guilds.Add(guild);
        master.Renown += 15;
        guild.FoundedEvent = Tell("event.guild_founded", 45, [("figure", master), ("guild", guild), ("site", seat), ("civ", realm)],
            [("work_key", work.Key)], [OriginOf(realm, work)], seat);
    }

    /// <summary>The best of those of the town who are known already, or someone new.</summary>
    private Figure MasterFor(Occupation work, Site seat, Realm realm)
    {
        int maturity = realm.Race.MaturityAge;
        // Not someone so old that the guild must soon choose again.
        if (Story.Living.Where(f => f.Occupation == work && f.Home == seat && Story.IsAdult(f) && Story.AgeOf(f) <= maturity + 20 && CanLead(f, seat)
            && !_guilds.Exists(g => g.EndedEvent is null && g.Head == f)).MaxBy(f => f.Traits["skill_craft"]) is { } known)
        {
            return known;
        }
        Figure master = Story.AddPerson(realm, _dice.Range(maturity + 5, maturity + 15), seat, race: State.Definitions.FindRace(seat.RaceKey));
        Learn(master, work);
        return master;
    }

    /// <summary>A guild ends with its town, or when too few are left, and needs a new master when the old one is gone.</summary>
    private void Review(Guild guild)
    {
        if (guild.Seat.Owner is not { } realm)
        {
            End(guild, "ruined", guild.Seat.RuinedEvent);
            return;
        }
        if (WorkersOf(guild.Work, guild.Seat) * 3 < _rules.Guilds.LeastWorkers)
        {
            End(guild, "empty", guild.FoundedEvent);
            return;
        }
        if (IsLed(guild))
        {
            return;
        }
        Figure old = guild.Head;
        guild.Head = MasterFor(guild.Work, guild.Seat, realm);
        Tell("event.guild_passed", 25, [("figure", guild.Head), ("guild", guild), ("old_head", old)],
            [("variant", old.IsAlive ? "left" : "died")], [old.DeathEvent ?? guild.FoundedEvent], guild.Seat);
    }

    private void End(Guild guild, string how, HistoryEvent? cause) =>
        guild.EndedEvent = Tell("event.guild_ended", 40, [("guild", guild)], [("variant", how)], [cause], guild.Seat);

    private void CountGuilds(Realm realm)
    {
        realm.GuildEffects.Clear();
        foreach (Guild guild in Living.Where(g => g.Seat.Owner == realm))
        {
            foreach ((string effect, int percent) in _rules.Guilds.Effects[guild.Work.Field])
            {
                realm.GuildEffects[effect] = realm.GuildEffects.GetValueOrDefault(effect) + percent;
            }
        }
    }
}
