using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// Conquered towns that remember the realm they belonged to. When it is gone they may
/// rise against the one that holds them. If they win they found a realm: the old one
/// again if an heir of its house leads them, or else a new one.
/// In a long chronicle a few realms swallow all the others. Then their own far provinces
/// break away, so that the world does not fall silent.
/// </summary>
internal sealed class Uprisings(Chronicle story) : Chapter(story)
{
    /// <summary>After this many years under another realm, a town has forgotten the old one.</summary>
    private const int Memory = 250;

    /// <summary>The years a people needs to recover from its defeat.</summary>
    private const int YearsToRecover = 5;

    /// <summary>The months of peace after an uprising that succeeds, for the old master.</summary>
    private const int MonthsOfPeace = 180;

    private const int StandingWithOldMaster = -60;

    /// <summary>Until then the borders of the backstory hold. Those who only want the first century get it as it is.</summary>
    private const int CenturyOfOldBorders = 100;

    /// <summary>The chance in a year that a province breaks away, in permille, for each realm that the world has lost.</summary>
    private const int CallOfTheProvinces = 9;

    /// <summary>The first years of a ruler, and those without money, are when governors dare it.</summary>
    private const int WeakYears = 10;
    private const int WeakFactor = 3;

    /// <summary>A smaller realm is close enough to its throne.</summary>
    private const int LeastTowns = 5;

    private readonly Pcg32 _provinces = story.State.Stream("chronicle_provinces");
    private readonly int _usual = story.State.LivingRealms.Count;

    public void EndYear()
    {
        if (Year > CenturyOfOldBorders && _usual > State.LivingRealms.Count)
        {
            LoseProvince();
        }
        foreach (Realm realm in Story.LivingRealms)
        {
            if (Discontented(realm) is { } towns && Story.Stirs(realm, realm.Dice, UnrestIn(realm, towns)))
            {
                RiseUp(realm, towns);
            }
        }
    }

    /// <summary>The towns of the largest fallen people that a realm rules, or null if there is none.</summary>
    private Site[]? Discontented(Realm realm) => Story.SitesOf(realm)
        .Where(s => !s.IsCapital && s.ChangedYear > Year - Memory
            && s.Kin is { IsFallen: true } kin && kin.Fell <= Year - YearsToRecover)
        .GroupBy(s => s.Kin!)
        .OrderByDescending(g => g.Sum(s => s.TotalPopulation)).ThenBy(g => g.Key.Id)
        .FirstOrDefault()?.ToArray();

    /// <summary>The chance of an uprising in a year, in permille.</summary>
    private int UnrestIn(Realm realm, Site[] towns)
    {
        Realm kin = towns[0].Kin!;
        int unrest = 14 + 6 * Math.Min(towns.Length, 5);
        unrest += kin.Race != realm.Race ? 8 : 0;
        unrest += kin.Faith != realm.Faith ? 5 : 0;
        unrest += Array.Exists(towns, t => t.RiteBan is not null) ? 15 : 0;
        unrest += realm.YearsBroke > 0 ? 15 : 0;
        unrest += Story.War.InWar(realm) ? 10 : 0;
        unrest -= realm.Ruler.Traits["skill_rule"] / 10 + Chronicle.BonusOf(realm, "order") / 2;
        return Math.Max(2, unrest);
    }

    private void RiseUp(Realm master, Site[] towns)
    {
        Pcg32 dice = master.Dice;
        Realm kin = towns[0].Kin!;
        Site seat = Array.Find(towns, s => s == kin.Capital) ?? Chronicle.Largest(towns)!;
        Figure? heir = Story.Court.HeirOfFallen(kin);
        int maturity = kin.Race.MaturityAge;
        Figure leader = heir ?? Story.AddPerson(master, dice.Range(maturity + 5, maturity + 30), seat, race: kin.Race);
        HistoryEvent uprising = Tell("event.uprising", 60,
            [("figure", leader), ("site", seat), ("civ", master), ("old_civ", kin)], causes: [kin.EndedEvent, .. towns.Select(t => t.RiteBan)], site: seat);

        int rebels = Chronicle.ArmyOf(kin.ValueOf("war"), towns.Sum(s => s.TotalPopulation)) * 3 + leader.Traits["skill_war"] / 4;
        int army = Story.ArmyOf(master) / (Story.War.InWar(master) ? 2 : 1);
        if (dice.ChancePermille(1000 * rebels / Math.Max(1, rebels + army)))
        {
            Secede(master, kin, towns, seat, leader, heir is not null, uprising);
        }
        else
        {
            Crush(master, towns, seat, leader, uprising);
        }
    }

    private void Crush(Realm master, Site[] towns, Site seat, Figure leader, HistoryEvent uprising)
    {
        int deaths = 0;
        foreach (Site town in towns)
        {
            int dead = town.TotalPopulation * master.Dice.Range(3, 12) / 100;
            Chronicle.AddPeople(town, -dead);
            town.State = "state.declining";
            deaths += dead;
        }
        HistoryEvent defeat = Tell("event.uprising_crushed", 55, [("figure", leader), ("civ", master), ("site", seat)],
            [("deaths", deaths)], [uprising], seat);
        if (master.Dice.ChancePermille(600))
        {
            Story.Kill(leader, "event.executed", 55, [("civ", master)], [("cause_key", "cause.treason")], [defeat], seat);
        }
        else
        {
            Story.Court.Exile(master, leader, defeat);
        }
    }

    /// <summary>The towns leave their master and found a realm.</summary>
    private void Secede(Realm master, Realm kin, Site[] towns, Site seat, Figure leader, bool isHeir, HistoryEvent uprising)
    {
        Name name = isHeir ? kin.Name : State.Names.Pick("entity", master.Dice, "place", kin.Race.Language, "realm");
        Realm realm = Story.NewRealms.Raise(kin, name, Story.CellOf(seat), new(kin.Values));
        Part(master, realm, towns, seat, leader, isHeir, uprising, isHeir ? "restored" : "new");
        // Those of its people who still live under others look to the new realm now.
        foreach (Site site in State.Sites.Where(s => s.Kin == kin))
        {
            site.Kin = realm;
        }
    }

    /// <summary>
    /// The realm with the most towns may lose those that lie nearer to a great town far away than to its seat.
    /// The governor there has served the old ruler, and does not bow to a new or a poor one.
    /// </summary>
    private void LoseProvince()
    {
        Realm master = Story.LivingRealms.MaxBy(r => Story.SitesOf(r).Length)!;
        Site[] own = Story.SitesOf(master);
        bool isWeak = master.YearsBroke > 0 || master.Ruler.CrownedEvent?.Year > Year - WeakYears;
        int chance = CallOfTheProvinces * (_usual - State.LivingRealms.Count) * (isWeak ? WeakFactor : 1);
        if (!_provinces.ChancePermille(chance) || own.Length < LeastTowns || Story.War.HasRebellion(master))
        {
            return;
        }
        Site seat = own.Where(s => !s.IsCapital).MaxBy(s => (long)s.TotalPopulation * RealmPlacement.SquareRoot(s.SquaredDistanceTo(master.Capital)))!;
        Site[] towns = [.. own.Where(s => !s.IsCapital && s.SquaredDistanceTo(seat) < s.SquaredDistanceTo(master.Capital))];
        int maturity = master.Race.MaturityAge;
        Figure governor = Story.Court.RestlessNobleOf(master) ?? Story.AddPerson(master, _provinces.Range(maturity + 10, maturity + 30), seat);
        var values = master.Values.OrderBy(v => v.Key, StringComparer.Ordinal)
            .ToDictionary(v => v.Key, v => Math.Clamp(v.Value + _provinces.Range(-25, 25), 0, 100));
        Name name = State.Names.Pick("entity", _provinces, "place", master.Race.Language, "realm");
        Realm realm = Story.NewRealms.Raise(master, name, Story.CellOf(seat), values);
        Part(master, realm, towns, seat, governor, false, master.BrokeEvent is { } broke && master.YearsBroke > 0 ? broke : master.Ruler.CrownedEvent, "province");
        foreach (Site town in towns)
        {
            town.Kin = realm;
        }
    }

    /// <summary>Gives some towns of a realm to a new one, which begins with them.</summary>
    /// <param name="variant">How it is told.</param>
    private void Part(Realm master, Realm realm, Site[] towns, Site seat, Figure leader, bool isHeir, HistoryEvent? why, string variant)
    {
        realm.Capital = seat;
        HistoryEvent secession = Tell("event.civ_seceded", 80,
            [("civ", realm), ("from", master), ("site", seat), ("figure", leader)],
            [("variant", variant)], [why], seat);
        realm.FoundedEvent = secession;

        seat.IsCapital = true;
        foreach (Site town in towns)
        {
            Story.Transfer(town, realm, secession);
            town.CapturedFrom = master;
            Story.Relics.FollowOwnerOf(town);
        }
        foreach (Figure figure in Story.Living.Where(f => f.IsAlive && f.Realm == master && f.House is null
            && f.Office is null && !f.IsBusy && towns.Contains(f.Home)))
        {
            figure.Realm = realm;
        }

        Story.NewRealms.Establish(realm, master, leader, isHeir);
        Story.SetStanding(master, realm, StandingWithOldMaster);
        Story.RelationOf(master, realm)!.SouredBy = secession;
        master.Claims.Add(seat);
        master.Weariness = Math.Max(master.Weariness, MonthsOfPeace);
    }
}
