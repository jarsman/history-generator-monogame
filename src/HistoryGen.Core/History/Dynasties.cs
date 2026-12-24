using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.History;

/// <summary>
/// The ruling houses, worked out backwards from today's ruler. A ruler dies in a
/// war, in a plague or by murder when the backstory has one at that time, and
/// otherwise of old age or illness.
/// </summary>
internal sealed class Dynasties
{
    private readonly HistoryState _state;
    private readonly Realm _realm;
    private readonly Race _race;
    private readonly Pcg32 _rng;

    private Dynasties(HistoryState state, Realm realm)
    {
        _state = state;
        _realm = realm;
        _race = realm.Race;
        _rng = state.Stream("dynasty", realm.Id);
    }

    public static void BuildAll(HistoryState state)
    {
        foreach (Realm realm in state.LivingRealms)
        {
            new Dynasties(state, realm).TellLivingHouse();
        }
        foreach (Realm realm in state.FallenRealms)
        {
            new Dynasties(state, realm).TellFallenHouse();
        }
        // A marriage lasts until one of the two dies.
        foreach (FigureLink link in state.Links.Where(l => l.Type == "link.spouse"))
        {
            link.EndYear = link.Figure.DeathYear is { } own && link.Other.DeathYear is { } others
                ? Math.Min(own, others)
                : link.Figure.DeathYear ?? link.Other.DeathYear;
        }
    }

    private void TellLivingHouse()
    {
        int maturity = _race.MaturityAge;
        IntRange life = _race.Lifespan;
        List<int> births = PickBirthYears();
        int generations = births.Count;
        int currentAge = -births[^1];

        Dynasty house = AddHouse(0);
        List<Figure> rulers = _realm.Rulers;
        foreach (int birth in births)
        {
            rulers.Add(_state.AddPerson(_race, birth, _realm.Capital, house));
        }
        house.Founder = rulers[0];
        _realm.House = house;

        int start = FoundHouse(house, generations);
        for (int k = 0; k < generations; k++)
        {
            Figure ruler = rulers[k];
            Figure? heir = k < generations - 1 ? rulers[k + 1] : null;
            Figure? spouse = heir is not null || currentAge > maturity + 2 ? Marry(ruler, heir) : null;
            if (heir is null)
            {
                _realm.Ruler = ruler;
                AddSiblings(ruler, k > 0 ? rulers[k - 1] : null, start);
                AddChildren(ruler, spouse);
                break;
            }
            // The heir has grown up, and there is time left for the rulers still to come.
            int heirsAfter = generations - 2 - k;
            int earliest = Math.Max(start + 2, heir.BirthYear + maturity * 2 / 3);
            int latest = Math.Min(ruler.BirthYear + life.High, -1 - heirsAfter * 2);
            int natural = ruler.BirthYear + _rng.Range(life);
            int death = Math.Min(Math.Clamp(natural, earliest, Math.Max(earliest, latest)), -1 - heirsAfter);
            HistoryEvent deathEvent = EndRuler(ruler, death, earliest);
            start = ruler.DeathYear!.Value;
            LeaveThrone(ruler, start);
            TakeThrone(heir, start);
            TellAccession(heir, start, 55, deathEvent);
        }
    }

    /// <summary>The births of three to five generations of rulers, oldest first. A house of the strongest is younger.</summary>
    private List<int> PickBirthYears()
    {
        int maturity = _race.MaturityAge;
        int generations = _race.Succession == "succession.strongest" ? _rng.Range(1, 3) : _rng.Range(3, 5);
        int oldest = Math.Max(maturity + 5, Math.Min(_race.Lifespan.Low - 2, maturity + _race.Generation.High));
        var births = new List<int> { -_rng.Range(maturity + 4, oldest) };
        for (int k = 1; k < generations; k++)
        {
            births.Add(births[^1] - _rng.Range(_race.Generation));
        }
        births.Reverse();
        // The house cannot be older than the realm.
        while (births.Count > 1 && births[0] + maturity < _realm.Founded)
        {
            births.RemoveAt(0);
        }
        return births;
    }

    /// <summary>The founder takes the throne, with the realm or after an older house. Returns the year.</summary>
    private int FoundHouse(Dynasty house, int generations)
    {
        Figure founder = house.Founder;
        int year = Math.Max(
            founder.BirthYear + _race.MaturityAge + _rng.Range(0, Math.Max(1, _race.Generation.Low / 2)), _realm.Founded);
        year = Math.Min(year, -1 - (generations - 1) * 2);
        house.FoundedYear = year;

        string how = "how.with_realm";
        HistoryEvent? cause = _realm.FoundedEvent;
        if (year - _realm.Founded > 3)
        {
            (how, cause) = EndPreviousHouse(founder, year);
        }
        TellBirth(founder, 20);
        house.FoundedEvent = _state.AddEvent("event.dynasty_founded", year, 65,
            [("figure", founder), ("dynasty", house), ("civ", _realm)], [("how_key", how)], [cause], _realm.Capital,
            month: HistoryState.Month(_rng));
        TakeThrone(founder, year); // the event above already says so
        return year;
    }

    /// <summary>The last ruler of the house before this one died without an heir, or was overthrown.</summary>
    private (string How, HistoryEvent Death) EndPreviousHouse(Figure founder, int year)
    {
        IntRange life = _race.Lifespan;
        Dynasty old = AddHouse(_realm.Founded);
        old.EndedYear = year;
        Figure last = _state.AddPerson(_race, year - _rng.Range(_race.MaturityAge + 10, life.Low), _realm.Capital, old);
        old.Founder = last;
        int took = Math.Max(_realm.Founded, last.BirthYear + _race.MaturityAge + _rng.Range(0, 10));
        TakeThrone(last, Math.Min(took, year - 1));
        LeaveThrone(last, year);

        int overthrown = 250 + _race.Aggression * 5 + (_race.Succession == "succession.strongest" ? 300 : 0);
        if (_rng.ChancePermille(overthrown))
        {
            founder.Traits["ambition"] = _rng.Range(70, 100);
            return ("how.usurped", _state.Kill(last, year, "event.usurpation", 70, _rng,
                [("usurper", founder), ("civ", _realm)], site: _realm.Capital));
        }
        return ("how.line_ended", _state.Kill(last, year, "event.figure_died", 45, _rng,
            cause: NaturalCause(year - last.BirthYear), site: _realm.Capital));
    }

    /// <summary>A wedding, and the birth of the heir if there is one to come.</summary>
    private Figure Marry(Figure ruler, Figure? heir)
    {
        int third = _race.Generation.Low / 3;
        int maturity = _race.MaturityAge;
        int birth = ruler.BirthYear + _rng.Range(-third, third);
        Realm? foreign = _rng.ChancePermille(250) ? PickForeignHouse(ruler.BirthYear + maturity) : null;
        Figure spouse = _state.AddPerson(_race, birth, (foreign ?? _realm).Capital,
            sex: ruler.Sex == "sex.female" ? "sex.male" : "sex.female");
        int wed = Math.Max(ruler.BirthYear, birth) + maturity + _rng.Range(0, Math.Max(1, _race.Generation.Low / 4));
        wed = Math.Min(wed, heir is null ? -1 : Math.Min(heir.BirthYear - 1, -1));

        TellBirth(spouse, 10);
        Link(ruler, spouse, "link.spouse", wed);
        Link(spouse, ruler, "link.spouse", wed);
        HistoryEvent wedding = _state.AddEvent("event.married", wed, 25, [("figure", ruler), ("spouse", spouse)],
            site: _realm.Capital, month: HistoryState.Month(_rng));
        if (foreign is not null)
        {
            _state.AddEvent("event.alliance_formed", wed, 50,
                [("party_a", _realm), ("party_b", foreign), ("figure", ruler), ("spouse", spouse)],
                causes: [wedding], site: _realm.Capital, month: HistoryState.Month(_rng));
            _realm.Allies.Add((foreign, wed));
            foreign.Allies.Add((_realm, wed));
        }
        if (heir is not null)
        {
            TellBirth(heir, 25, ruler, spouse);
        }
        int age = _rng.Range(_race.Lifespan);
        if (birth + age < 0)
        {
            _state.Kill(spouse, Math.Max(birth + age, wed + 1), "event.figure_died", 15, _rng,
                cause: NaturalCause(age), site: _realm.Capital);
        }
        return spouse;
    }

    /// <summary>Another realm of the same race that stood at the time.</summary>
    private Realm? PickForeignHouse(int year)
    {
        Realm[] realms = [.. _state.LivingRealms.Where(r => r != _realm && r.Race == _race && r.Founded < year)];
        return realms.Length == 0 ? null : _rng.Pick(realms);
    }

    /// <summary>The death of a ruler, about this year. A war or a plague at that time can move it a little.</summary>
    private HistoryEvent EndRuler(Figure ruler, int year, int earliest)
    {
        foreach (War war in _state.Wars)
        {
            if (!war.Involves(_realm) || year < war.Start || year > war.End || war.Battles.Count == 0 || !_rng.ChancePermille(450))
            {
                continue;
            }
            Battle[] battles = [.. war.Battles.Where(b => b.Year >= earliest && b.Year <= -1)];
            if (battles.Length > 0)
            {
                Battle battle = _rng.Pick(battles);
                ruler.SlainBy = war.EnemyOf(_realm);
                return FallInBattle(ruler, battle, ruler.SlainBy, 60);
            }
        }
        if (_state.Plagues.Find(p => p.Realm == _realm && Math.Abs(p.Year - year) <= 2 && p.Year >= earliest) is { } plague)
        {
            return _state.Kill(ruler, plague.Year, "event.figure_died", 45, _rng,
                cause: "cause.plague", causes: [plague.Event], site: _realm.Capital);
        }
        return _rng.ChancePermille(70)
            ? _state.Kill(ruler, year, "event.assassinated", 65, _rng, [("civ", _realm)], site: _realm.Capital)
            : _state.Kill(ruler, year, "event.figure_died", 40, _rng,
                cause: NaturalCause(year - ruler.BirthYear), site: _realm.Capital);
    }

    /// <summary>Brothers and sisters of today's ruler, one of whom may claim the throne.</summary>
    private void AddSiblings(Figure ruler, Figure? parent, int reignStart)
    {
        if (parent is null)
        {
            return;
        }
        bool eldestRules = _race.Succession == "succession.eldest_child";
        int count = _rng.Range(_race.Children) - 1;
        for (int k = 0; k < count; k++)
        {
            int offset = _rng.Range(1, Math.Max(2, _race.Generation.Low / 2));
            // If the eldest child rules, every sibling is younger.
            if (!eldestRules && _rng.ChancePermille(400))
            {
                offset = -offset;
            }
            int birth = Math.Max(ruler.BirthYear + offset, parent.BirthYear + _race.MaturityAge);
            Figure sibling = _state.AddPerson(_race, birth, _realm.Capital, ruler.House);
            if (sibling.BirthYear >= -1)
            {
                continue;
            }
            TellBirth(sibling, 15, parent);
            if (_rng.ChancePermille(150))
            {
                int death = Math.Min(sibling.BirthYear + _rng.Range(1, Math.Max(2, _race.MaturityAge)), -1);
                _state.Kill(sibling, death, "event.figure_died", 20, _rng, cause: "cause.illness", site: _realm.Capital);
                continue;
            }
            _realm.Siblings.Add(sibling);
            bool wantsThrone = reignStart - sibling.BirthYear >= _race.MaturityAge
                && (!eldestRules || sibling.Traits["ambition"] >= 70);
            if (wantsThrone && _realm.Claimant is null && _rng.ChancePermille(650))
            {
                sibling.Traits["ambition"] = Math.Max(sibling.Traits["ambition"], _rng.Range(60, 100));
                HistoryEvent dispute = _state.AddEvent("event.succession_disputed", reignStart, 70,
                    [("figure", ruler), ("rival", sibling), ("civ", _realm)], site: _realm.Capital, month: HistoryState.Month(_rng));
                Link(ruler, sibling, "link.rival", reignStart);
                Link(sibling, ruler, "link.rival", reignStart);
                _realm.Claimant = new Claim(sibling, dispute);
            }
        }
    }

    private void AddChildren(Figure ruler, Figure? spouse)
    {
        if (spouse is null)
        {
            return;
        }
        int count = _rng.Range(_race.Children);
        int first = Math.Max(ruler.BirthYear, spouse.BirthYear) + _race.MaturityAge + 1;
        for (int k = 0; k < count; k++)
        {
            int birth = _rng.Range(first, Math.Max(first, -1));
            if (birth > -1)
            {
                break;
            }
            Figure child = _state.AddPerson(_race, birth, _realm.Capital, ruler.House);
            TellBirth(child, 25, ruler, spouse);
            _realm.Children.Add(child);
        }
    }

    /// <summary>Of a fallen realm only the first ruler is known, and the last, who died with it.</summary>
    private void TellFallenHouse()
    {
        int maturity = _race.MaturityAge;
        Site capital = _realm.Capital;
        Dynasty house = AddHouse(_realm.Founded);
        house.EndedYear = _realm.Fell;
        _realm.House = house;
        Figure first = _state.AddPerson(_race, _realm.Founded - _rng.Range(maturity + 2, maturity * 2 + 5), capital, house);
        house.Founder = first;
        house.FoundedEvent = _state.AddEvent("event.dynasty_founded", _realm.Founded, 55,
            [("figure", first), ("dynasty", house), ("civ", _realm)], [("how_key", "how.with_realm")],
            [_realm.FoundedEvent], capital);
        TakeThrone(first, _realm.Founded);

        Battle? lastBattle = _realm.LastWar?.Battles[^1];
        int end = lastBattle?.Year ?? _realm.Fell;
        int firstDeath = Math.Min(first.BirthYear + _rng.Range(_race.Lifespan), end - 2);
        firstDeath = Math.Max(firstDeath, _realm.Founded + 1);
        _state.Kill(first, firstDeath, "event.figure_died", 35, _rng, cause: "cause.old_age", site: capital);
        LeaveThrone(first, firstDeath);

        int lastStart = _rng.Range(firstDeath, Math.Max(firstDeath, end - 1));
        Figure last = _state.AddPerson(_race, lastStart - _rng.Range(maturity, maturity + 20), capital, house);
        TakeThrone(last, lastStart);
        TellAccession(last, lastStart, 45);
        if (lastBattle is not null)
        {
            FallInBattle(last, lastBattle, _realm.Conqueror!, 65);
        }
        else if (_realm.CollapseCause == "cause.collapse_civil_war")
        {
            _state.Kill(last, _realm.Fell, "event.assassinated", 60, _rng, [("civ", _realm)], causes: [_realm.EndedEvent], site: capital);
        }
        else if (_realm.DestroyedBy is { } lair)
        {
            _state.Kill(last, _realm.Fell, "event.figure_slain", 65, _rng, [("slayer", lair.Beast)], site: capital);
        }
        else
        {
            string cause = _realm.CollapseCause == "cause.collapse_plague" ? "cause.plague" : "cause.illness";
            _state.Kill(last, _realm.Fell, "event.figure_died", 45, _rng, cause: cause, site: capital);
        }
        LeaveThrone(last, last.DeathYear!.Value);
        _realm.Ruler = last;
    }

    private Dynasty AddHouse(int founded) => _state.AddHouse(_rng, _realm, founded);

    private HistoryEvent FallInBattle(Figure figure, Battle battle, Realm enemy, int importance) =>
        _state.Kill(figure, battle.Year, "event.died_in_battle", importance, _rng,
            [("site", battle.Site), ("enemy", enemy)], causes: [battle.Event], site: battle.Site);

    private string NaturalCause(int age) => age >= _race.Lifespan.Low ? "cause.old_age" : "cause.illness";

    private void TakeThrone(Figure figure, int year) =>
        _state.Positions.Add(new PositionHeld(figure, _realm, _race.Position, year));

    private void LeaveThrone(Figure figure, int year)
    {
        foreach (PositionHeld held in _state.Positions.Where(p => p.Figure == figure && p.EndYear is null))
        {
            held.EndYear = year;
        }
    }

    private void TellAccession(Figure figure, int year, int importance, HistoryEvent? cause = null) =>
        _state.AddEvent("event.took_position", year, importance, [("figure", figure), ("civ", _realm)],
            [("position_key", _race.Position)], [cause], _realm.Capital, month: HistoryState.Month(_rng));

    private void TellBirth(Figure figure, int importance, params ReadOnlySpan<Figure> parents)
    {
        var who = new List<(string, Subject)> { ("figure", figure) };
        foreach (Figure parent in parents)
        {
            who.Add((who.Count == 1 ? "parent" : "parent2", parent));
            Link(parent, figure, "link.child", figure.BirthYear);
            Link(figure, parent, "link.parent", figure.BirthYear);
        }
        // The founders of a realm were born before its seat was built.
        Site? birthplace = figure.Home is { } home && home.FoundedYear <= figure.BirthYear ? home : null;
        _state.AddEvent("event.figure_born", figure.BirthYear, importance, [.. who], site: birthplace,
            month: HistoryState.Month(_rng));
    }

    private void Link(Figure figure, Figure other, string type, int year) =>
        _state.Links.Add(new FigureLink(figure, other, type, year));
}
