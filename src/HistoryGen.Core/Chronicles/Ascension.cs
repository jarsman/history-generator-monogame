using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The path of ascension: how a mortal takes the place of a god. A few people
/// withdraw into the wild and break through from stage to stage. Each stage makes
/// their life longer, and each try may cost them their mind or their life. At the
/// last stage they challenge the god with the weakest following.
/// </summary>
internal sealed class Ascension : Chapter
{
    /// <summary>From this stage on no illness touches them, and they take disciples.</summary>
    private const int MasterStage = 2;

    /// <summary>
    /// The prayers of two or three realms are as much as a god can hold. In a long history the same few gods
    /// are shared by ever more realms, and without a limit heaven would close to mortals.
    /// </summary>
    private const int MostDevotion = 120;

    private static readonly int[] BreakthroughImportance = [25, 45, 55, 70];

    private readonly Pcg32 _dice;
    private readonly AscensionRules _rules;
    private readonly MortalTies _ties;
    private readonly Schools _schools;
    private readonly Ways _ways;
    private readonly Canons _canons;
    private readonly Dictionary<Figure, Cultivator> _cultivators = [];
    private int _lastThrone = -1000;
    private int _monthOfLeaving;

    public Ascension(Chronicle story)
        : base(story)
    {
        _rules = Rules.Ascension;
        _dice = State.Stream("ascension");
        _ties = new MortalTies(story);
        _schools = new Schools(story);
        _ways = new Ways(story, _schools);
        _canons = new Canons(story, _schools);
    }

    public IEnumerable<Cultivator> Walking => Records.Cultivators.Where(c => c.State == CultivatorState.Walking);

    /// <summary>The lifespan of a figure in percent of that of the race.</summary>
    public int LifePercentOf(Figure figure) =>
        _cultivators.GetValueOrDefault(figure) is { } cultivator ? StageOf(cultivator).Life : 100;

    public bool IsBeyondIllness(Figure figure) => _cultivators.GetValueOrDefault(figure) is { Stage: >= MasterStage };

    /// <summary>Once a year someone may set out. For each cultivator the year turns in a month of their own.</summary>
    public void PlayMonth()
    {
        if (Story.Month == 1)
        {
            _monthOfLeaving = _dice.Range(1, 12);
        }
        if (Story.Month == _monthOfLeaving)
        {
            if (Year == 1)
            {
                _canons.RecallLost();
            }
            if (Year == 1 && _dice.ChancePermille(_rules.HermitPermille))
            {
                RevealHermit();
            }
            if (!IsFull && _dice.ChancePermille(_rules.PathPermille))
            {
                SetOut();
            }
        }
        // Those who set out this month wait for the next year.
        int known = Records.Cultivators.Count;
        for (int i = 0; i < known; i++)
        {
            Cultivator cultivator = Records.Cultivators[i];
            if (cultivator.Figure.LifeMonth != Story.Month || cultivator.SetOut == Year)
            {
                continue;
            }
            if (cultivator.State == CultivatorState.Walking)
            {
                Cultivate(cultivator);
            }
            else if (cultivator.State == CultivatorState.Mad)
            {
                Rampage(cultivator);
            }
            else if (cultivator.State == CultivatorState.Ascended)
            {
                _ties.LookBack(cultivator);
            }
        }
    }

    public void EndYear()
    {
        _canons.EndYear();
        _schools.EndYear();
    }

    /// <summary>The god with the weakest following, among those someone still prays to.</summary>
    public Deity? WeakestGod() =>
        State.Entities.OfType<Deity>().Where(g => g.EndedEvent is null && FollowersOf(g).Any()).MinBy(MightOf);

    public void Finish()
    {
        foreach (Cultivator cultivator in Records.Cultivators)
        {
            if (cultivator.State != CultivatorState.Ascended && !cultivator.Figure.IsAlive)
            {
                cultivator.State = CultivatorState.Dead;
            }
        }
    }

    public bool IsFull => Walking.Count() >= _rules.MaxWalkers;

    public bool IsAtThreshold(Cultivator cultivator) => cultivator.Stage == _rules.Stages.Length - 1;

    public Stage StageOf(Cultivator cultivator) => _rules.Stages[cultivator.Stage];

    // Setting out.

    /// <summary>Someone with the mind for it leaves their life behind, or a nobody does.</summary>
    private void SetOut()
    {
        Figure figure = FindNewcomer(_dice);
        Motive motive = _ties.FindMotive(figure);
        if (_schools.FindFor(figure, _dice) is { } school)
        {
            Teach(school.Head, figure, motive);
            return;
        }
        Cultivator cultivator = Begin(figure, 0, null, motive);
        cultivator.LastEvent = Tell("event.path_taken", 40, [.. PartsOf(figure), .. LostOf(motive)],
            [("variant", "why"), ("motive_key", motive.Key), ("way_key", cultivator.Way.Key)], [motive.Why], figure.Home);
        _ties.LeaveBehind(cultivator);
    }

    public Figure FindNewcomer(Pcg32 dice)
    {
        Figure[] fit = [.. Story.Living.Where(IsFit)];
        // Those with a killer to hunt come first.
        Figure[] wronged = [.. fit.Where(f => _ties.LossOf(f)?.Killer is not null)];
        fit = wronged.Length > 0 ? wronged : fit;
        return fit.Length > 0 && !dice.ChancePermille(_rules.CommonerPermille) ? dice.Pick(fit) : AddCommoner();
    }

    /// <summary>Someone finds a book, and it does not let them go.</summary>
    public Cultivator BeginWith(Canon canon, Figure figure, HistoryEvent find)
    {
        Cultivator cultivator = Begin(figure, 0, null, new Motive("motive.book", Why: find), canon);
        cultivator.LastEvent = Tell("event.path_taken", 40, PartsOf(figure),
            [("variant", "why"), ("motive_key", "motive.book"), ("way_key", canon.Way.Key)], [find], figure.Home);
        _ties.LeaveBehind(cultivator);
        return cultivator;
    }

    private static (string, Subject)[] LostOf(Motive motive) => motive.Lost is { } lost ? [("lost", lost)] : [];

    private bool IsFit(Figure figure) =>
        figure is { IsAlive: true, Goal: null, IsBusy: false, Home: not null }
        && !_cultivators.ContainsKey(figure)
        && Story.RaceOf(figure) is { } race && Story.IsAdult(figure) && !IsRuler(figure)
        && Story.AgeOf(figure) < race.Lifespan.Low
        && figure.Traits["piety"] + figure.Traits["skill_lore"] + figure.Traits["ambition"] >= (_ties.LossOf(figure) is null ? 180 : 130);

    private Figure AddCommoner()
    {
        Realm realm = _dice.Pick(State.LivingRealms);
        Site[] sites = Story.SitesOf(realm);
        int maturity = realm.Race.MaturityAge;
        return Story.AddPerson(realm, _dice.Range(maturity, maturity + 15), sites.Length > 0 ? _dice.Pick(sites) : realm.Capital);
    }

    /// <summary>A hermit who set out long before the chronicle comes to light.</summary>
    private void RevealHermit()
    {
        Figure figure = AddCommoner();
        int stage = 1 + _dice.Index(3);
        int oldest = Story.RaceOf(figure)!.Lifespan.High;
        figure.BirthYear = Year - _dice.Range(oldest, oldest * _rules.Stages[stage].Life / 100 * 3 / 5);
        Cultivator cultivator = Begin(figure, stage, null);
        cultivator.LastEvent = Tell("event.hermit_found", 45, PartsOf(figure),
            [("age", Story.AgeOf(figure)), ("stage_key", StageOf(cultivator).Key), ("way_key", cultivator.Way.Key)], site: figure.Home);
        Harden(figure, stage * 8);
    }

    public Cultivator Begin(Figure figure, int stage, Cultivator? master, Motive? motive = null, Canon? canon = null)
    {
        Pcg32 dice = State.Stream("cultivator", figure.Id);
        (int, int) hermitage = FindHermitage(figure.Home!, dice);
        int talent = dice.Range(0, 100);
        if (master is not null)
        {
            talent = Math.Max(talent, 50); // a master does not take just anyone
        }
        if (motive?.Killer is not null)
        {
            talent = Math.Max(talent, 70); // nothing drives anyone like a wrong
        }
        var cultivator = new Cultivator(figure, dice, talent, Year, master?.Way ?? canon?.Way ?? _ways.Choose(figure, dice), master, hermitage)
        {
            Stage = stage,
            Motive = motive,
            Canon = canon ?? master?.Canon,
        };
        Records.Cultivators.Add(cultivator);
        _cultivators[figure] = cultivator;
        Story.Offices.Vacate(figure);
        figure.IsRecluse = true;
        Story.SetGoal(figure, new Goal("goal.ascend"));
        return cultivator;
    }

    /// <summary>The strangest land within a few days of home.</summary>
    private (int X, int Y) FindHermitage(Site home, Pcg32 dice)
    {
        WorldMap map = State.Map;
        (int X, int Y) best = home.Cell;
        int strangest = -1;
        for (int attempt = 0; attempt < 30; attempt++)
        {
            int x = home.X + dice.Range(-10, 10);
            int y = home.Y + dice.Range(-10, 10);
            if (x < 0 || y < 0 || x >= map.Size || y >= map.Size || map.Water[y * map.Size + x] != Water.Land)
            {
                continue;
            }
            int strangeness = map.Strangeness[y * map.Size + x];
            if (strangeness > strangest)
            {
                strangest = strangeness;
                best = (x, y);
            }
        }
        return best;
    }

    private static (string, Subject)[] PartsOf(Figure figure) => [("figure", figure), ("site", figure.Home!)];

    // The path.

    private void Cultivate(Cultivator cultivator)
    {
        if (!cultivator.Figure.IsAlive)
        {
            Die(cultivator);
            return;
        }
        (int x, int y) = cultivator.Hermitage;
        cultivator.Progress += 3 + cultivator.Way.Pace + (cultivator.Canon?.Gift.Pace ?? 0) + cultivator.Talent / 10 + State.Map.Strangeness[y * State.Map.Size + x] / 25
            + (cultivator.Master?.State == CultivatorState.Walking ? 3 : 0)
            + (cultivator.Motive?.Killer is { IsAlive: true } ? 5 : 0);
        if (cultivator.Stage >= MasterStage)
        {
            if (cultivator.Dice.ChancePermille(_rules.DisciplePermille))
            {
                TakeDisciple(cultivator);
            }
            if (cultivator.Dice.ChancePermille(_rules.BandPermille))
            {
                SlayBand(cultivator);
            }
        }
        _ways.Practice(cultivator);
        if (cultivator.Figure.IsAlive)
        {
            _canons.Write(cultivator);
        }
        if (!cultivator.Figure.IsAlive)
        {
            Die(cultivator);
            return;
        }
        if (cultivator.Progress < StageOf(cultivator).Need)
        {
            return;
        }
        if (IsAtThreshold(cultivator))
        {
            LookToHeaven(cultivator);
        }
        else
        {
            BreakThrough(cultivator);
        }
    }

    private void Die(Cultivator cultivator)
    {
        cultivator.State = CultivatorState.Dead;
        PassOn(cultivator);
    }

    /// <summary>What a master knew goes to the disciples who are still on the path.</summary>
    private void PassOn(Cultivator master)
    {
        foreach (Cultivator disciple in Walking.Where(c => c.Master == master))
        {
            disciple.Progress += 25;
        }
    }

    /// <param name="luck">Added to the odds, in permille.</param>
    public void BreakThrough(Cultivator cultivator, int luck = 0)
    {
        Figure figure = cultivator.Figure;
        Stage stage = StageOf(cultivator);
        Stage next = _rules.Stages[cultivator.Stage + 1];
        (string, DbValue)[] details = [("stage_key", next.Key)];
        if (cultivator.Dice.ChancePermille(stage.Odds + cultivator.Talent * 2 + luck))
        {
            (string Key, Figure? Left)? price = _ties.PriceOf(cultivator);
            cultivator.Stage++;
            cultivator.Progress = 0;
            Harden(figure, 8);
            figure.Renown += 10;
            (string, Subject)[] who = PartsOf(figure);
            if (price is { } paid)
            {
                who = paid.Left is { } left ? [.. who, ("left", left)] : who;
                details = [.. details, ("variant", "price"), ("price_key", paid.Key)];
            }
            cultivator.LastEvent = Tell("event.breakthrough", BreakthroughImportance[cultivator.Stage - 1], who,
                details, [cultivator.LastEvent], figure.Home);
            if (price is { } owed)
            {
                _ties.Pay(cultivator, owed.Key, owed.Left, cultivator.LastEvent);
            }
            return;
        }
        int roll = cultivator.Dice.Index(1000);
        int death = stage.Death * cultivator.Way.Death / 100 * (cultivator.Canon?.Gift.Death ?? 100) / 100;
        if (roll < death)
        {
            Story.Kill(figure, "event.tribulation_death", 50, details: details, causes: [cultivator.LastEvent]);
            Die(cultivator);
        }
        else if (roll < death + (stage.Madness * cultivator.Way.Madness / 100 * (cultivator.Canon?.Gift.Madness ?? 100) / 100))
        {
            cultivator.State = CultivatorState.Mad;
            figure.Goal = null;
            cultivator.LastEvent = Tell("event.cultivator_mad", 60, PartsOf(figure), details, [cultivator.LastEvent], figure.Home);
        }
        else
        {
            cultivator.Progress /= 3;
            cultivator.LastEvent = Tell("event.breakthrough_failed", 25, PartsOf(figure), details, [cultivator.LastEvent], figure.Home);
        }
    }

    public static void Harden(Figure figure, int amount)
    {
        foreach (string trait in (string[])["skill_war", "skill_lore", "bravery"])
        {
            figure.Traits[trait] = Math.Min(100, figure.Traits[trait] + amount);
        }
    }

    private void TakeDisciple(Cultivator master)
    {
        const int MostDisciples = 3;
        Site home = master.Figure.Home!;
        if (IsFull || Walking.Count(c => c.Master == master) >= MostDisciples || !IsLive(home.Owner))
        {
            return;
        }
        Realm realm = home.Owner;
        int maturity = realm.Race.MaturityAge;
        Figure figure = Story.AddPerson(realm, master.Dice.Range(maturity, maturity + 10), home);
        Teach(master, figure, _ties.FindMotive(figure));
    }

    /// <summary>A disciple goes the way of the master. With the first one, the master has a school.</summary>
    private void Teach(Cultivator master, Figure figure, Motive motive)
    {
        Cultivator disciple = Begin(figure, 0, master, motive);
        State.AddLink(new FigureLink(master.Figure, figure, "link.disciple", Year));
        State.AddLink(new FigureLink(figure, master.Figure, "link.master", Year));
        (string, Subject)[] who = [("figure", figure), ("master", master.Figure), ("site", figure.Home!), .. LostOf(motive)];
        disciple.LastEvent = Tell("event.disciple_taken", 30, master.School is { } known ? [.. who, ("school", known)] : who,
            [("variant", master.School is null ? "why" : "school"), ("motive_key", motive.Key)], [master.LastEvent, motive.Why], figure.Home);
        if (master.School is null)
        {
            _schools.Found(master, disciple);
        }
        disciple.School = master.School;
    }

    /// <summary>A strong hermit clears out monsters that live too near.</summary>
    private void SlayBand(Cultivator cultivator)
    {
        (int x, int y) = cultivator.Hermitage;
        Band? band = Story.Wild.Bands.Find(b =>
            (b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y) <= _rules.BandReach * _rules.BandReach
            && b.Strength <= PowerOf(cultivator));
        if (band is null)
        {
            return;
        }
        HistoryEvent victory = Tell("event.band_destroyed", 45, [("figure", cultivator.Figure), ("band", band)],
            [("variant", "cultivator")], [band.FoundedEvent], band.Nest, (band.X, band.Y));
        cultivator.Figure.Renown += 15;
        Story.Wild.End(band, victory);
    }

    /// <summary>The strength in a fight of anyone, on the path or not.</summary>
    public int StrengthOf(Figure figure) => _cultivators.GetValueOrDefault(figure) is { } cultivator
        ? PowerOf(cultivator)
        : figure.Traits["skill_war"] / 2 + figure.Traits["bravery"] / 4;

    public int PowerOf(Cultivator cultivator)
    {
        Dictionary<string, int> traits = cultivator.Figure.Traits;
        return StageOf(cultivator).Power + cultivator.Talent / 4 + cultivator.Way.Power + (cultivator.Canon?.Gift.Power ?? 0) + cultivator.Flock / 6
            + (traits["skill_war"] + traits["skill_lore"] + traits["bravery"]) / 6;
    }

    /// <summary>Someone who lost their mind falls on the towns nearby, until someone stops them.</summary>
    private void Rampage(Cultivator cultivator)
    {
        Figure figure = cultivator.Figure;
        Pcg32 dice = cultivator.Dice;
        if (!figure.IsAlive)
        {
            cultivator.State = CultivatorState.Dead;
            return;
        }
        if (!dice.ChancePermille(_rules.RampagePermille)
            || Story.Wild.NearestTown(cultivator.Hermitage, _rules.RampageReach) is not { } town || !IsLive(town.Owner))
        {
            return;
        }
        Realm realm = town.Owner;
        int dead = Math.Max(1, Math.Min(town.TotalPopulation / 10, (cultivator.Stage + 1) * dice.Range(10, 40)));
        Chronicle.AddPeople(town, -dead);
        HistoryEvent rampage = Tell("event.cultivator_rampage", 50, [("figure", figure), ("site", town), ("civ", realm)],
            [("dead", dead)], [cultivator.LastEvent], town);
        if (cultivator.School is { } school)
        {
            _schools.Ban(realm, school, rampage);
        }
        Hunt(cultivator, realm, rampage, town);
    }

    /// <summary>The realm sends its champion or marshal after a cultivator who killed its people.</summary>
    public void Hunt(Cultivator cultivator, Realm realm, HistoryEvent crime, Site town)
    {
        Figure figure = cultivator.Figure;
        Pcg32 dice = cultivator.Dice;
        bool isMad = cultivator.State == CultivatorState.Mad;
        Figure? hunter = Offices.HolderOf(realm, Offices.Champion) ?? Offices.HolderOf(realm, Offices.Marshal);
        if (hunter is null || hunter == figure || hunter.IsBusy || !dice.ChancePermille(600))
        {
            return;
        }
        // The hunter does not ride alone.
        int attack = Story.ArmyOf(realm) / 3 + hunter.Traits["skill_war"] / 2 + hunter.Traits["bravery"] / 4 + dice.Range(0, 60);
        if (attack > PowerOf(cultivator) + dice.Range(0, 40))
        {
            Story.Kill(figure, isMad ? "event.mad_cultivator_slain" : "event.blood_cultivator_slain", 60,
                [("slayer", hunter), ("civ", realm)], causes: [crime], site: town);
            hunter.Renown += 30;
            cultivator.State = CultivatorState.Dead;
        }
        else if (dice.ChancePermille(400))
        {
            Story.Kill(hunter, isMad ? "event.slain_by_mad_cultivator" : "event.slain_by_blood_cultivator", 50,
                [("slayer", figure), ("civ", realm)], causes: [crime], site: town);
        }
    }

    // Heaven.

    public IEnumerable<Realm> FollowersOf(Deity god) => State.LivingRealms.Where(r => r.Faith.Gods.Contains(god));

    /// <summary>The strength of a god is the devotion of the realms that pray to it.</summary>
    private int MightOf(Deity god) => _rules.GodStrength + Math.Min(MostDevotion, FollowersOf(god).Sum(r => r.Devotion)) / 2;

    /// <summary>At the threshold they wait for a god to weaken, but not forever.</summary>
    private void LookToHeaven(Cultivator cultivator)
    {
        if (Year - _lastThrone < _rules.HeavenRest || WeakestGod() is not { } god)
        {
            return;
        }
        Figure figure = cultivator.Figure;
        figure.Goal?.Target = god;
        cultivator.YearsWaited++;
        if (MightOf(god) > PowerOf(cultivator) + 20 && cultivator.YearsWaited <= _rules.Patience)
        {
            return;
        }
        Pcg32 dice = cultivator.Dice;
        HistoryEvent challenge = Tell("event.heaven_challenged", 75, [.. PartsOf(figure), ("god", god)],
            [("domain_key", god.Domain)], [cultivator.LastEvent], figure.Home);
        if (PowerOf(cultivator) + dice.Range(0, 80) > MightOf(god) + dice.Range(0, 60))
        {
            Ascend(cultivator, god, challenge);
            return;
        }
        if (dice.ChancePermille(600))
        {
            Story.Kill(figure, "event.struck_from_heaven", 75, [("god", god)], causes: [challenge]);
            Die(cultivator);
        }
        else
        {
            cultivator.LastEvent = Tell("event.cast_down", 60, [.. PartsOf(figure), ("god", god)], causes: [challenge], site: figure.Home);
            cultivator.Stage--;
            cultivator.Progress = 0;
            cultivator.YearsWaited = 0;
        }
        foreach (Realm realm in FollowersOf(god))
        {
            Religion.Inspire(realm, 10);
        }
    }

    /// <summary>A mortal takes the throne of a god, with its domain, its temples and its faithful.</summary>
    private void Ascend(Cultivator cultivator, Deity old, HistoryEvent challenge)
    {
        Figure figure = cultivator.Figure;
        Site home = figure.Home!;
        var god = new Deity(State.Entities.Count + 1, figure.RaceKey, figure.Name, old.DomainRules)
        {
            Parent = old.Parent,
            Ascent = new Ascent(figure, old, Year),
        };
        State.Entities.Add(god);
        _lastThrone = Year;
        cultivator.God = god;
        cultivator.State = CultivatorState.Ascended;
        _ties.Remember(cultivator);
        HistoryEvent ascent = Story.Kill(figure, "event.ascended", 95, [("god", god), ("old_god", old), ("site", home)],
            [("domain_key", god.Domain)], [challenge], home);
        cultivator.LastEvent = ascent;
        god.FoundedEvent = ascent;
        PassOn(cultivator);

        Realm[] flock = [.. FollowersOf(old)];
        foreach (Faith faith in State.Faiths)
        {
            int throne = faith.Gods.IndexOf(old);
            if (throne >= 0)
            {
                faith.Gods[throne] = god;
                Story.Faith.MakeHoly(faith, home, "holy.ascension", ascent);
            }
        }
        old.EndedEvent = Cast(old, god, cultivator, ascent);
        Realm? homeland = IsLive(figure.Realm) ? figure.Realm : null;
        if (homeland is not null && !homeland.Faith.Gods.Contains(god))
        {
            Welcome(homeland, god, ascent, home);
        }
        foreach (Realm realm in flock)
        {
            // A god is never left without a single realm that prays to it.
            bool isLast = realm == flock[^1] && !FollowersOf(god).Any(r => r != realm);
            Judge(realm, god, old, homeland, ascent, mustKneel: isLast);
        }
    }

    /// <summary>The homeland of the new god prayed to others, and now prays to this one too.</summary>
    private void Welcome(Realm realm, Deity god, HistoryEvent ascent, Site home)
    {
        realm.Faith.Gods.Add(god);
        Story.Faith.MakeHoly(realm.Faith, home, "holy.ascension", ascent);
        realm.Devotion = Math.Max(realm.Devotion, 70);
        realm.Favour = Math.Max(realm.Favour, 80);
        Tell("event.god_welcomed", 55, [("civ", realm), ("god", god), ("faith", realm.Faith)], [("domain_key", god.Domain)],
            [ascent], realm.Capital);
    }

    /// <summary>The god who lost falls to earth as a great beast, leaves a relic, or fades.</summary>
    private HistoryEvent Cast(Deity old, Deity god, Cultivator victor, HistoryEvent ascent)
    {
        (string, Subject)[] who = [("old_god", old), ("god", god)];
        if (_dice.ChancePermille(_rules.BeastPermille))
        {
            IReadOnlyList<Creature> creatures = State.Definitions.Creatures;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Creature creature = _dice.Pick(creatures);
                if (Story.Wild.FindLair(creature, _dice) is not { } cell)
                {
                    continue; // not every world has land for every kind of beast
                }
                Lair lair = Story.Wild.MakeLair(creature, cell, _dice, old.Name);
                HistoryEvent fall = Tell("event.god_fallen", 80, [.. who, ("beast", lair.Beast), ("site", lair.Site)],
                    [("variant", "beast"), ("creature_key", creature.Key)], [ascent], lair.Site);
                Story.Wild.OpenLair(lair, fall);
                return fall;
            }
        }
        if (!_dice.ChancePermille(_rules.RelicPermille))
        {
            return Tell("event.god_fallen", 70, who, [("variant", "faded"), ("domain_key", old.Domain)], [ascent]);
        }
        Race race = Story.RaceOf(victor.Figure)!;
        string type = _dice.Pick(race.ArtifactTypes);
        // It falls into a ruin if there is one, and else into the wild near the hermitage.
        Site[] ruins = [.. State.Sites.Where(s => s.IsRuined && !s.IsLair)];
        Site? ruin = ruins.Length > 0 ? _dice.Pick(ruins) : null;
        string material = _dice.Pick(State.Definitions.ArtifactMaterials[type]);
        Artifact relic = State.AddArtifact(_dice, type, material, 100, null, race);
        (int, int) place = ruin?.Cell ?? victor.Hermitage;
        who = [.. who, ("artifact", relic)];
        HistoryEvent gift = Tell("event.god_fallen", 80, ruin is null ? who : [.. who, ("site", ruin)],
            [("variant", ruin is null ? "relic_wilds" : "relic"), ("artifact_type_key", type)], [ascent], ruin, place);
        relic.CreatedEvent = gift;
        RelicKeeper.Lose(relic, place, gift);
        return gift;
    }

    /// <summary>A realm of the old god kneels to the new one, or breaks away under the old rite.</summary>
    private void Judge(Realm realm, Deity god, Deity old, Realm? homeland, HistoryEvent ascent, bool mustKneel)
    {
        bool isHome = realm == homeland;
        if (isHome || realm.HasOpenSplit || mustKneel
            || !_dice.ChancePermille(_rules.RefusePermille + realm.Devotion * 3 - 150))
        {
            realm.Devotion = isHome ? 70 : 45;
            realm.Favour = isHome ? 80 : 50;
            Tell("event.god_accepted", 50, [("civ", realm), ("god", god), ("faith", realm.Faith)], [("domain_key", god.Domain)],
                [ascent], realm.Capital);
            return;
        }
        Faith oldFaith = realm.Faith;
        Faith sect = Founding.AddFaith(State, _dice, realm, oldFaith, 60);
        HistoryEvent refusal = Tell("event.old_rite", 70,
            [("civ", realm), ("god", god), ("old_god", old), ("faith", sect), ("old_faith", oldFaith)],
            causes: [ascent], site: realm.Capital);
        Story.Faith.KeepOldRite(realm, sect, god, refusal);
        realm.Favour = 40;
        if (homeland is not null)
        {
            realm.Grudges[homeland] = new Grudge("cause.false_god", refusal);
            Story.ShiftStanding(realm, homeland, -40, refusal);
        }
    }
}
