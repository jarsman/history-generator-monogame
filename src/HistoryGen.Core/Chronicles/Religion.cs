using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The gods are real. They bless the realms that pray to them, answer some
/// prayers with miracles, and strike those who desecrate their holy places.
/// </summary>
internal sealed class Religion(Chronicle story) : Chapter(story)
{
    /// <summary>A faith gets a new saint at most this often, in years.</summary>
    private const int YearsBetweenSaints = 12;

    private const int YearsBetweenMoods = 15;

    private readonly Dictionary<Faith, int> _lastSaint = [];

    /// <summary>The holy sites of the records by faith, in the same order.</summary>
    private readonly Dictionary<Faith, List<HolySite>> _holySites = [];

    /// <summary>The percent bonus of a realm's gods, in full at a devotion of 50.</summary>
    public static int BonusOf(Realm realm, string effect)
    {
        int bonus = 0;
        foreach (Deity god in realm.Faith.Gods)
        {
            bonus += god.DomainRules.Effects.GetValueOrDefault(effect);
        }
        return bonus * Math.Min(realm.Devotion, 100) / 50;
    }

    public static void Inspire(Realm realm, int change) => realm.Devotion = Math.Clamp(realm.Devotion + change, 0, 100);

    public static void Please(Realm realm, int change) => realm.Favour = Math.Clamp(realm.Favour + change, 0, 100);

    /// <summary>The gods of a faith are angry at a realm that put one of its preachers to death.</summary>
    public static void OnMartyr(Realm realm, Faith faith, HistoryEvent death)
    {
        if (faith != realm.Faith && faith.Gods.Count > 0)
        {
            Anger(realm, faith, death);
        }
    }

    /// <summary>How hot the faith burns: devotion times the piety of the faith.</summary>
    public static int ZealOf(Realm realm) => realm.Devotion * realm.Faith.Piety / 100;

    /// <summary>How a realm stands with its gods when it enters the chronicle.</summary>
    public static void Enrol(Realm realm)
    {
        realm.Devotion = 30 + realm.Faith.Piety / 3;
        realm.Favour = realm.Devotion;
    }

    public void SetUp()
    {
        foreach (Faith faith in State.Faiths)
        {
            RaiseGods(faith, null);
        }
        foreach (Realm realm in State.LivingRealms)
        {
            if (!HolySitesOf(realm.Faith).Any())
            {
                Site seat = Array.Find(Story.SitesOf(realm), s => s.Type == "site.monastery") ?? realm.Capital;
                MakeHoly(realm.Faith, seat, "holy.founding", realm.Faith.FoundedEvent);
            }
        }
        foreach (Realm realm in State.LivingRealms)
        {
            Enrol(realm);
            WriteDown(realm);
        }
    }

    public void EndYear()
    {
        foreach (Realm realm in Story.LivingRealms)
        {
            ChangeMood(realm);
            SendVision(realm);
            OpenSpring(realm);
            StrikeInAnger(realm);
            WriteDown(realm);
        }
    }

    // Faiths.

    /// <summary>A faith takes the gods of another, or keeps those of the faith it left and finds new ones.</summary>
    public void TellConversion(Realm realm, Faith to, int importance, HistoryEvent? cause)
    {
        Tell("event.conversion", importance, [("civ", realm), ("faith", to), ("old_faith", realm.Faith)],
            causes: [cause], site: realm.Capital);
        ChangeFaith(realm, to);
    }

    /// <summary>A split left by the backstory plays out. Other realms may take the faith of a friend.</summary>
    public void Convert(Realm realm)
    {
        if (realm.HasOpenSplit)
        {
            if (realm.Dice.ChancePermille(60))
            {
                SettleSplit(realm, realm.Split!);
            }
            return;
        }
        // A lax realm listens to strangers.
        if (!realm.Dice.ChancePermille(realm.Devotion >= 30 ? 6 : 16))
        {
            return;
        }
        Realm? friend = State.LivingRealms.Find(o =>
            o.Faith != realm.Faith
            && (realm.SwornAllies.Contains(o) || (Story.AreNeighbours(realm, o) && Story.StandingOf(realm, o) >= 20)));
        if (friend is not null)
        {
            TellConversion(realm, friend.Faith, 55, null);
            Story.ShiftStanding(realm, friend, 10);
        }
    }

    /// <summary>Rarely a prophet leads a realm away from its faith.</summary>
    public void BreakAway()
    {
        Pcg32 dice = Story.WorldDice;
        if (!dice.ChancePermille(15))
        {
            return;
        }
        Realm realm = dice.Pick(State.LivingRealms);
        if (realm.HasOpenSplit || realm.NewSect?.Year > Year - 30)
        {
            return;
        }
        int maturity = realm.Race.MaturityAge;
        Faith old = realm.Faith;
        Faith sect = Founding.AddFaith(State, dice, realm, old, 50);
        Figure prophet = Story.AddPerson(realm, dice.Range(maturity + 5, maturity * 3), realm.Capital);
        prophet.Traits["piety"] = dice.Range(80, 100);
        HistoryEvent schism = Tell("event.schism", 65, [("faith", sect), ("old_faith", old), ("figure", prophet), ("civ", realm)],
            causes: [old.FoundedEvent], site: realm.Capital);
        JoinSect(realm, sect, schism);
        ProclaimGods(sect, old, schism);
    }

    /// <summary>A realm that will not kneel to a new god keeps the others, or finds gods of its own.</summary>
    public void KeepOldRite(Realm realm, Faith sect, Deity refused, HistoryEvent cause)
    {
        List<Deity> kept = [.. realm.Faith.Gods.Where(g => g != refused)];
        JoinSect(realm, sect, cause);
        if (kept.Count > 0)
        {
            sect.Gods = kept;
        }
        else
        {
            ProclaimGods(sect, null, cause);
        }
    }

    // Holy places.

    /// <summary>Does nothing if it is holy to them already.</summary>
    public void MakeHoly(Faith faith, Site site, string reason, HistoryEvent? why)
    {
        if (!IsHolyTo(site, faith))
        {
            var holy = new HolySite(faith, site, reason, Year, why);
            Records.HolySites.Add(holy);
            if (!_holySites.TryGetValue(faith, out List<HolySite>? known))
            {
                _holySites[faith] = known = [];
            }
            known.Add(holy);
        }
    }

    /// <summary>The holiest place of a realm's faith, or else a monastery, or else the capital.</summary>
    public Site ShrineOf(Realm realm)
    {
        if (HolySitesOf(realm.Faith).FirstOrDefault() is { } holy)
        {
            return holy;
        }
        if (realm.Faith.FoundedEvent?.Site is { IsRuined: false, IsLair: false } origin)
        {
            return origin;
        }
        return Array.Find(Story.SitesOf(realm), s => s.Type == "site.monastery") ?? realm.Capital;
    }

    /// <summary>A holy place of this realm's faith that a realm of another faith holds, if it is zealous enough to care.</summary>
    public Site? HolyPlaceHeldBy(Realm realm, Realm other) =>
        other.Faith == realm.Faith || ZealOf(realm) < 25
            ? null
            : _holySites.GetValueOrDefault(realm.Faith)?.Find(h => h.Site.Owner == other && !h.Site.IsRuined)?.Site;

    /// <summary>What made a site holy to a faith.</summary>
    public HistoryEvent? ReasonFor(Faith faith, Site site) =>
        Records.HolySites.Find(h => h.Faith == faith && h.Site == site)?.Event;

    /// <summary>A zealous conqueror may tear down the altars of another faith.</summary>
    public void OnCaptured(Site site, Realm victor, HistoryEvent cause)
    {
        foreach (HolySite holy in Records.HolySites)
        {
            if (holy.Site == site && holy.Faith != victor.Faith && ZealOf(victor) >= 20 && victor.Dice.ChancePermille(500))
            {
                Desecrate(holy, victor, cause);
                return;
            }
        }
    }

    public void OnSacked(Site site, Realm attacker, HistoryEvent cause)
    {
        foreach (HolySite holy in Records.HolySites.Where(h => h.Site == site))
        {
            Desecrate(holy, attacker, cause);
        }
    }

    public static void OnTemple(Realm realm)
    {
        realm.Temples++;
        Inspire(realm, 8);
        Please(realm, 5);
    }

    // Miracles.

    /// <summary>A god of healing may stay a plague, and give back half of the dead.</summary>
    public bool StaysPlague(Realm realm, Site site, int deaths, HistoryEvent plague)
    {
        Inspire(realm, -8);
        if (Pray(realm, "miracle.plague_stayed", realm.Dice) is not { } god)
        {
            return false;
        }
        WorkMiracle(realm, god, "plague_stayed", site, plague);
        Chronicle.AddPeople(site, deaths / 2);
        site.State = "state.thriving";
        return true;
    }

    /// <summary>False if the people have to help themselves.</summary>
    public bool EndsFamine(Realm realm, int deaths, HistoryEvent famine)
    {
        Inspire(realm, -5);
        if (Pray(realm, "miracle.famine_ended", realm.Dice) is not { } god)
        {
            return false;
        }
        WorkMiracle(realm, god, "famine_ended", realm.Capital, famine);
        Chronicle.AddPeople(realm.Capital, deaths / 2);
        return true;
    }

    public bool HealsRuler(Realm realm, Figure ruler)
    {
        if (Pray(realm, "miracle.ruler_healed", Story.DiceOf(ruler)) is not { } god)
        {
            return false;
        }
        WorkMiracle(realm, god, "ruler_healed", realm.Capital, null, ("figure", ruler));
        ruler.Traits["piety"] = Math.Min(100, ruler.Traits["piety"] + 20);
        return true;
    }

    /// <summary>A god may shield the faithful from a disaster.</summary>
    /// <param name="domains">Those whose gods can.</param>
    /// <returns>The miracle, if there was one.</returns>
    public HistoryEvent? Shield(Realm realm, string[] domains, Site site, string disasterKey, Pcg32 dice)
    {
        if (!dice.ChancePermille(Math.Max(0, realm.Favour - 30) * 4)
            || realm.Faith.Gods.Find(g => domains.Contains(g.Domain)) is not { } god)
        {
            return null;
        }
        HistoryEvent miracle = Tell("event.miracle", 55, [("god", god), ("civ", realm), ("site", site)],
            [("variant", "disaster_spared"), ("disaster_key", disasterKey)], site: site);
        MakeHoly(realm.Faith, site, "holy.miracle", miracle);
        Inspire(realm, 8);
        Please(realm, -15);
        return miracle;
    }

    /// <summary>The weaker side prays before a battle, and its god may turn the day.</summary>
    /// <returns>What to add to its strength.</returns>
    public int AidInBattle(Realm realm, int strength, int enemyStrength, Site site, Pcg32 dice)
    {
        if (strength >= enemyStrength || Year - realm.LastBattleAid < 8
            || Pray(realm, "miracle.battle_turned", dice) is not { } god)
        {
            return 0;
        }
        realm.LastBattleAid = Year;
        WorkMiracle(realm, god, "battle_turned", site, null);
        return enemyStrength - strength + enemyStrength / 2;
    }

    /// <summary>Someone pious and famous becomes a saint, and their tomb a holy place.</summary>
    public void OnDeath(Figure figure, HistoryEvent death)
    {
        if (death.Type is "event.ascended" or "event.blood_cultivator_slain" // a god has no tomb, and who lived on blood is no saint
            || figure.Traits["piety"] < 85 || figure.Renown < 25 || !IsLive(figure.Realm))
        {
            return;
        }
        Realm realm = figure.Realm;
        Faith faith = realm.Faith;
        if (Year - _lastSaint.GetValueOrDefault(faith, Realm.Never) < YearsBetweenSaints)
        {
            return;
        }
        _lastSaint[faith] = Year;
        Site tomb = death.Site is { IsRuined: false, IsLair: false } site ? site : realm.Capital;
        HistoryEvent veneration = Tell("event.saint_venerated", 50, [("figure", figure), ("faith", faith), ("site", tomb)],
            causes: [death], site: tomb);
        MakeHoly(faith, tomb, "holy.saint", veneration);
        Inspire(realm, 10);
        Please(realm, 10);
    }

    private static void ChangeFaith(Realm realm, Faith to)
    {
        realm.Faith = to;
        realm.Devotion = 35;
        realm.Favour = 30;
    }

    private static void Anger(Realm realm, Faith faith, HistoryEvent cause)
    {
        var wrath = new Wrath(faith, cause);
        int known = realm.Wraths.FindIndex(w => w.Faith == faith);
        if (known >= 0)
        {
            realm.Wraths[known] = wrath;
        }
        else
        {
            realm.Wraths.Add(wrath);
        }
    }

    private void JoinSect(Realm realm, Faith sect, HistoryEvent cause)
    {
        sect.FoundedEvent = cause;
        realm.NewSect = new NewSect(cause, realm.Faith, sect, Year);
        realm.Faith = sect;
        realm.Devotion = 60;
    }

    /// <summary>The old faith wins, or the new one, or the quarrel makes a new enemy.</summary>
    private void SettleSplit(Realm realm, StorySeed split)
    {
        var newFaith = split.Party<Faith>("faith");
        var oldFaith = split.Party<Faith>("old_faith");
        int roll = realm.Dice.Index(100);
        if (roll < 45)
        {
            HistoryEvent victory = Tell("event.faith_prevailed", 60, [("faith", newFaith), ("old_faith", oldFaith), ("civ", realm)],
                causes: [split.Cause], site: realm.Capital);
            split.Resolve(victory, "outcome.new_faith_prevailed");
        }
        else if (roll < 75)
        {
            HistoryEvent restoration = Tell("event.conversion", 60, [("civ", realm), ("faith", oldFaith), ("old_faith", newFaith)],
                causes: [split.Cause], site: realm.Capital);
            ChangeFaith(realm, oldFaith);
            split.Resolve(restoration, "outcome.old_faith_restored");
        }
        else if (State.LivingRealms.Find(o => o.Faith == oldFaith && o != realm) is { } enemy)
        {
            realm.Grudges[enemy] = new Grudge("cause.faith", split.Cause);
        }
    }

    // Gods.

    /// <summary>One to three gods for a faith. A sect keeps one god of the faith it left, and may find another.</summary>
    private void RaiseGods(Faith faith, Faith? parent)
    {
        Pcg32 dice = State.Stream("faith_gods", faith.Id);
        int count = 1 + dice.Index(3);
        if (parent is not null)
        {
            if (parent.Gods.Count > 0)
            {
                faith.Gods.Add(dice.Pick(parent.Gods));
            }
            count = dice.ChancePermille(500) ? 1 : 0;
        }
        for (int k = 0; k < count && PickDomain(dice, faith) is { } domain; k++)
        {
            Name name = State.Names.Pick("deity", dice, "person", State.Definitions.FindRace(faith.RaceKey)!.Language, "god");
            var god = new Deity(State.Entities.Count + 1, faith.RaceKey, name, domain)
            {
                Parent = faith,
                FoundedEvent = faith.FoundedEvent,
            };
            State.Entities.Add(god);
            faith.Gods.Add(god);
        }
    }

    /// <summary>Each god of a faith rules something else.</summary>
    private Domain? PickDomain(Pcg32 dice, Faith faith)
    {
        KeyValuePair<string, int>[] free =
            [.. Rules.Faith.RaceDomains[faith.RaceKey].Where(d => !faith.Gods.Exists(g => g.Domain == d.Key))];
        if (free.Length == 0)
        {
            return null;
        }
        int roll = dice.Index(free.Sum(d => d.Value));
        int pick = 0;
        while (roll >= free[pick].Value)
        {
            roll -= free[pick].Value;
            pick++;
        }
        return Rules.Domain(free[pick].Key);
    }

    private void ProclaimGods(Faith sect, Faith? parent, HistoryEvent cause)
    {
        RaiseGods(sect, parent);
        foreach (Deity god in sect.Gods.Where(g => g.Parent == sect))
        {
            god.FoundedEvent = Tell("event.new_god", 45, [("god", god), ("faith", sect)], [("domain_key", god.Domain)], [cause]);
        }
    }

    private IEnumerable<Site> HolySitesOf(Faith faith) =>
        _holySites.GetValueOrDefault(faith, []).Where(h => !h.Site.IsRuined).Select(h => h.Site);

    private bool IsHolyTo(Site site, Faith faith) => Records.HolySites.Exists(h => h.Site == site && h.Faith == faith);

    private void Desecrate(HolySite holy, Realm attacker, HistoryEvent cause)
    {
        HistoryEvent desecration = Tell("event.desecrated", 55, [("attacker", attacker), ("site", holy.Site), ("faith", holy.Faith)],
            causes: [cause], site: holy.Site);
        Anger(attacker, holy.Faith, desecration);
        if (attacker.Faith == holy.Faith)
        {
            Please(attacker, -40);
        }
    }

    /// <summary>The god that answers, if one can and will. A favour of 60 gives one prayer in five.</summary>
    private static Deity? Pray(Realm realm, string miracle, Pcg32 dice) =>
        GodWhoCan(realm, miracle) is { } god && dice.ChancePermille(Math.Max(0, realm.Favour - 20) * 5) ? god : null;

    private static Deity? GodWhoCan(Realm realm, string miracle) =>
        realm.Faith.Gods.Find(g => g.DomainRules.Miracles.Contains(miracle));

    private void WorkMiracle(
        Realm realm, Deity god, string variant, Site site, HistoryEvent? cause, params (string Role, Subject Subject)[] others)
    {
        HistoryEvent miracle = Tell("event.miracle", 60, [("god", god), ("civ", realm), ("site", site), .. others],
            [("variant", variant)], [cause], site);
        MakeHoly(realm.Faith, site, "holy.miracle", miracle);
        Inspire(realm, 10);
        Please(realm, -15); // the gods do not answer twice in a row
    }

    // The years.

    /// <summary>Devotion moves towards what temples and the high priest make of it, and favour follows.</summary>
    private void ChangeMood(Realm realm)
    {
        int target = 30 + realm.Temples * 6;
        target += (Offices.HolderOf(realm, Offices.HighPriest)?.Traits["piety"] ?? 0) / 4;
        target -= realm.YearsBroke > 0 ? 10 : 0;
        target = Math.Clamp(target, 5, 95);
        int before = realm.Devotion;
        Inspire(realm, (target - before) / 5);
        Please(realm, (realm.Devotion - realm.Favour) / 6 + 1);
        if (realm.Devotion >= 75 && before < 75 && Year - realm.LastFervour >= YearsBetweenMoods)
        {
            realm.LastFervour = Year;
            Tell("event.fervour", 45, [("civ", realm), ("faith", realm.Faith)], site: realm.Capital);
        }
    }

    /// <summary>A god appears to the most devout, who becomes a prophet.</summary>
    private void SendVision(Realm realm)
    {
        if (realm.Faith.Gods.Count == 0 || !realm.Dice.ChancePermille(realm.Favour / 2)
            || Story.Offices.MembersOf(realm).Where(f => f.Traits["piety"] >= 70).MaxBy(f => f.Traits["piety"]) is not { } seer)
        {
            return;
        }
        Deity god = realm.Dice.Pick(realm.Faith.Gods);
        HistoryEvent vision = Tell("event.vision", 40, [("figure", seer), ("god", god), ("civ", realm)],
            [("domain_key", god.Domain)], site: realm.Capital);
        seer.Traits["piety"] = Math.Min(100, seer.Traits["piety"] + 10);
        seer.Renown += 10;
        if (seer.Goal is null)
        {
            Story.SetGoal(seer, new Goal("goal.faith") { Cause = vision });
        }
        Inspire(realm, 3);
    }

    /// <summary>A spring of healing water makes a new holy place.</summary>
    private void OpenSpring(Realm realm)
    {
        if (realm.Favour < 55 || !realm.Dice.ChancePermille(30))
        {
            return;
        }
        Site[] sites = [.. Story.SitesOf(realm).Where(s => !IsHolyTo(s, realm.Faith))];
        if (sites.Length == 0 || GodWhoCan(realm, "miracle.spring") is not { } god)
        {
            return;
        }
        Site site = realm.Dice.Pick(sites);
        WorkMiracle(realm, god, "spring", site, null);
        Chronicle.AddWealth(site, 10);
        Chronicle.AddPeople(site, site.TotalPopulation / 10);
    }

    /// <summary>Angry gods strike once, or forget it after some years.</summary>
    private void StrikeInAnger(Realm realm)
    {
        foreach (Wrath wrath in realm.Wraths.ToArray())
        {
            wrath.YearsLeft--;
            List<Deity> gods = wrath.Faith.Gods;
            if (gods.Count == 0 || wrath.YearsLeft <= 0)
            {
                realm.Wraths.Remove(wrath);
                continue;
            }
            if (realm.Dice.ChancePermille(150 * gods.Sum(g => g.DomainRules.Wrath)))
            {
                realm.Wraths.Remove(wrath);
                Curse(realm, realm.Dice.Pick(gods), wrath.Cause);
            }
        }
    }

    private void Curse(Realm realm, Deity god, HistoryEvent offence)
    {
        string curse = realm.Dice.Pick<string>(["blight", "sickness", "storm", "struck_down"]);
        Site[] sites = Story.SitesOf(realm);
        if (Chronicle.Largest(sites) is not { } site)
        {
            return;
        }
        if (curse == "struck_down")
        {
            if (realm.Ruler.IsAlive)
            {
                Story.Kill(realm.Ruler, "event.divine_wrath", 70, [("god", god), ("civ", realm)], [("variant", curse)],
                    [offence], realm.Capital);
                Inspire(realm, 10);
                return;
            }
            curse = "storm";
        }
        HistoryEvent strike = Tell("event.divine_wrath", 60, [("god", god), ("civ", realm), ("site", site)],
            [("variant", curse)], [offence], site);
        Inspire(realm, 10);
        switch (curse)
        {
            case "blight":
                foreach (Site struck in sites)
                {
                    Chronicle.AddPeople(struck, -struck.TotalPopulation / 20);
                }
                break;
            case "sickness":
                Story.Towns.SpreadSickness(realm, strike, realm.Dice);
                break;
            default:
                foreach (Site struck in sites)
                {
                    Chronicle.AddWealth(struck, -10);
                }
                break;
        }
    }

    private void WriteDown(Realm realm) =>
        Records.Faiths.Add(new FaithYear(realm, Year, realm.Faith, realm.Devotion, realm.Favour));
}
