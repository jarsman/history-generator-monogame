using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The schools of those who want to ascend. A master with a disciple founds one. It passes from head
/// to head, splits when someone is passed over, feuds with others, and ends when a realm destroys it
/// or nobody is left to teach.
/// </summary>
internal sealed class Schools : Chapter
{
    /// <summary>Nobody joins a school whose way fits them this much worse than another.</summary>
    private const int Reluctance = 15;

    private readonly SchoolRules _rules;
    private readonly Pcg32 _dice;
    private readonly List<School> _schools = [];

    public Schools(Chronicle story)
        : base(story)
    {
        _rules = Rules.Ascension.Schools;
        _dice = State.Stream("schools");
    }

    private IEnumerable<School> Living => _schools.Where(s => s.EndedEvent is null);

    private IEnumerable<Cultivator> MembersOf(School school) =>
        Story.Ascension.Walking.Where(c => c.School == school && c.Figure.IsAlive);

    /// <summary>The school someone who sets out would ask to join, if any. In a small one the head has more time for them.</summary>
    public School? FindFor(Figure figure, Pcg32 dice)
    {
        if (!dice.ChancePermille(_rules.JoinPermille))
        {
            return null;
        }
        int best = Rules.Ascension.Ways.Max(w => Ways.FitOf(figure, w));
        return Living.Where(s => IsLed(s) && Ways.FitOf(figure, s.Way) >= best - Reluctance && s.Head.Figure != figure && (figure.Realm is null || !s.Bans.Contains(figure.Realm)))
            .MaxBy(s => Ways.FitOf(figure, s.Way) + (s.Head.Figure.Realm == figure.Realm ? 40 : 0) - 10 * MembersOf(s).Count());
    }

    public void Found(Cultivator master, Cultivator disciple)
    {
        master.School = Add(master, "event.school_founded", 50, null, [("figure", master.Figure), ("site", master.Figure.Home!), ("disciple", disciple.Figure)], [disciple.LastEvent]);
    }

    /// <summary>A realm outlaws a school, and may come for it later.</summary>
    public void Ban(Realm realm, School school, HistoryEvent cause)
    {
        if (school.EndedEvent is null && school.Bans.Add(realm))
        {
            school.LastBan = Tell("event.school_banned", 50, [("civ", realm), ("school", school)], causes: [cause], site: realm.Capital);
        }
    }

    /// <summary>The school of the dead does not forgive.</summary>
    public void OnKilling(Figure slayer, Figure dead, HistoryEvent death)
    {
        if (SchoolOf(slayer) is { } one && SchoolOf(dead) is { } other)
        {
            StartFeud(other, one, "feud.killing", death);
        }
    }

    /// <summary>
    /// A member has a book that the others do not know. The head may teach it to all, or call it a heresy.
    /// </summary>
    public void OnWriting(Cultivator reader, Canon canon)
    {
        if (reader.School is not { EndedEvent: null } school)
        {
            return;
        }
        Cultivator head = school.Head;
        if (head != reader && IsLed(school) && _dice.ChancePermille(Rules.Ascension.Canons.HeresyPermille))
        {
            School branch = Add(reader, "event.school_split", 60, school,
                [("figure", reader.Figure), ("rival", head.Figure), ("old_school", school), ("canon", canon)], [reader.LastEvent], "heresy");
            reader.School = branch;
            Story.Bonds.Strengthen(reader.Figure, head.Figure, Bonds.Rival, 60, branch.FoundedEvent);
            school.Feuds[branch] = branch.Feuds[school] = branch.FoundedEvent!;
            return;
        }
        school.Canon = canon;
        HistoryEvent lesson = Tell("event.canon_taught", 45, [("school", school), ("canon", canon), ("figure", reader.Figure)], causes: [reader.LastEvent], site: reader.Figure.Home);
        foreach (Cultivator member in MembersOf(school))
        {
            member.Canon = canon;
            member.LastEvent = member == reader ? member.LastEvent : lesson;
        }
    }

    public void EndYear()
    {
        foreach (School school in Living.ToArray())
        {
            if (!IsLed(school))
            {
                Succeed(school);
            }
        }
        foreach (School school in Living.ToArray())
        {
            Purge(school);
        }
        foreach (School school in Living.ToArray())
        {
            Quarrel(school);
        }
        foreach ((School one, School other) in Living.SelectMany(s => s.Feuds.Keys.Where(o => o.Id > s.Id).Select(o => (s, o))).ToArray())
        {
            Fight(one, other);
        }
    }

    private static bool IsLed(School school) =>
        school.Head is { State: CultivatorState.Walking, Figure.IsAlive: true } head && head.School == school;

    private School? SchoolOf(Figure figure) =>
        Records.Cultivators.Find(c => c.Figure == figure)?.School is { EndedEvent: null } school ? school : null;

    private School Add(
        Cultivator head, string type, int importance, School? parent, (string Role, Subject Subject)[] who, HistoryEvent?[] causes, string? variant = null)
    {
        Race race = Story.RaceOf(head.Figure)!;
        var school = new School(State.Entities.Count + 1, head.Way, State.Names.Pick("entity", _dice, "faith", race.Language, "place"), head)
        {
            Parent = parent,
            Canon = head.Canon,
        };
        State.Entities.Add(school);
        _schools.Add(school);
        // The story of the book tells who teaches from it.
        if (school.Canon is { } canon && !Array.Exists(who, w => w.Role == "canon"))
        {
            who = [.. who, ("canon", canon)];
        }
        school.FoundedEvent = Tell(type, importance, [.. who, ("school", school)], variant is null ? [("way_key", head.Way.Key)] : [("way_key", head.Way.Key), ("variant", variant)], causes, head.Figure.Home);
        return school;
    }

    // Heads.

    /// <summary>The one who came furthest leads next. Who came as far may not accept it.</summary>
    private void Succeed(School school)
    {
        Cultivator old = school.Head;
        HistoryEvent? end = old.Figure.DeathEvent ?? old.LastEvent;
        Cultivator[] heirs = [.. MembersOf(school).Where(c => c != old).OrderByDescending(c => c.Stage).ThenByDescending(c => c.Progress).ThenBy(c => c.SetOut)];
        if (heirs.Length == 0)
        {
            End(school, "empty", [("figure", old.Figure)], end);
            return;
        }
        Cultivator heir = heirs[0];
        school.Head = heir;
        string how = old.State == CultivatorState.Ascended ? "ascended" : old.Figure.IsAlive ? "mad" : "died";
        HistoryEvent passing = Tell("event.school_passed", 45, [("figure", heir.Figure), ("school", school), ("old_head", old.Figure)],
            [("variant", how)], [end], heir.Figure.Home);
        if (heirs.Length > 1 && _dice.ChancePermille(_rules.SplitPermille + heirs[1].Figure.Traits["ambition"] * 4))
        {
            Split(school, heir, heirs[1], heirs[2..], passing);
        }
    }

    private void Split(School school, Cultivator heir, Cultivator passedOver, Cultivator[] others, HistoryEvent passing)
    {
        School branch = Add(passedOver, "event.school_split", 55, school,
            [("figure", passedOver.Figure), ("rival", heir.Figure), ("old_school", school)], [passing]);
        passedOver.School = branch;
        foreach (Cultivator other in others.Where(_ => _dice.ChancePermille(400)))
        {
            other.School = branch;
        }
        Story.Bonds.Strengthen(passedOver.Figure, heir.Figure, Bonds.Rival, 60, branch.FoundedEvent);
        school.Feuds[branch] = branch.Feuds[school] = branch.FoundedEvent!;
    }

    private void End(School school, string how, (string Role, Subject Subject)[] who, params HistoryEvent?[] causes)
    {
        school.EndedEvent = Tell("event.school_ended", 50, [("school", school), .. who], [("variant", how)], causes);
        foreach (School other in school.Feuds.Keys)
        {
            other.Feuds.Remove(school);
        }
        school.Feuds.Clear();
        foreach (Cultivator member in Records.Cultivators.Where(c => c.School == school && c.State == CultivatorState.Walking && c.Figure.IsAlive))
        {
            member.School = null;
        }
    }

    // Enemies.

    /// <summary>A realm that outlawed a school in its own land sends its soldiers.</summary>
    private void Purge(School school)
    {
        Figure head = school.Head.Figure;
        if (!IsLed(school) || head.Home?.Owner is not { } realm || !IsLive(realm) || !school.Bans.Contains(realm)
            || !_dice.ChancePermille(_rules.PurgePermille))
        {
            return;
        }
        Cultivator[] members = [.. MembersOf(school)];
        // The disciples are few against an army, and most of it is the head who fights.
        int defence = Story.Ascension.PowerOf(school.Head) + (10 * members.Length) + _dice.Range(0, 80);
        if (Story.ArmyOf(realm) + _dice.Range(0, 80) <= defence)
        {
            head.Renown += 20;
            Tell("event.purge_repelled", 55, [("school", school), ("civ", realm), ("figure", head)], causes: [school.LastBan], site: head.Home);
            return;
        }
        HistoryEvent death = Story.Kill(head, "event.slain_in_purge", 60, [("civ", realm), ("school", school)], causes: [school.LastBan], site: head.Home);
        End(school, "purged", [("civ", realm)], death);
        foreach (Cultivator survivor in members.Where(m => m.Figure.IsAlive && m.Figure != realm.Ruler))
        {
            Story.Bonds.Strengthen(survivor.Figure, realm.Ruler, Bonds.Rival, 50, death);
        }
    }

    /// <summary>Two schools near each other want the same disciples, and nobody can stand a school of blood.</summary>
    private void Quarrel(School school)
    {
        School[] others = [.. Living.Where(o => o != school && !school.Feuds.ContainsKey(o))];
        if (!IsLed(school) || others.Length == 0 || !_dice.ChancePermille(_rules.FeudPermille))
        {
            return;
        }
        School other = _dice.Pick(others);
        bool isBlood = school.SpillsBlood != other.SpillsBlood;
        if (isBlood || school.Head.Figure.Realm == other.Head.Figure.Realm)
        {
            StartFeud(school, other, isBlood ? "feud.blood" : "feud.disciples", null);
        }
    }

    private void StartFeud(School one, School other, string reason, HistoryEvent? cause)
    {
        if (one == other || one.Feuds.ContainsKey(other))
        {
            return;
        }
        HistoryEvent feud = Tell("event.school_feud", 45, [("school", one), ("other", other)], [("reason_key", reason)], [cause ?? one.FoundedEvent, other.FoundedEvent]);
        one.Feuds[other] = other.Feuds[one] = feud;
    }

    /// <summary>In some years members of two schools at feud meet.</summary>
    private void Fight(School one, School other)
    {
        Cultivator[] first = [.. MembersOf(one)];
        Cultivator[] second = [.. MembersOf(other)];
        if (first.Length == 0 || second.Length == 0 || !_dice.ChancePermille(_rules.ClashPermille))
        {
            return;
        }
        Cultivator a = _dice.Pick(first);
        Cultivator b = _dice.Pick(second);
        bool firstWon = Story.Ascension.PowerOf(a) + _dice.Range(0, 60) > Story.Ascension.PowerOf(b) + _dice.Range(0, 60);
        (Cultivator winner, Cultivator loser) = firstWon ? (a, b) : (b, a);
        (School victor, School beaten) = firstWon ? (one, other) : (other, one);
        winner.Figure.Renown += 15;
        HistoryEvent why = one.Feuds[other];
        if (_dice.ChancePermille(250 + winner.Figure.Traits["cruelty"] * 3))
        {
            HistoryEvent death = Story.Kill(loser.Figure, "event.slain_in_feud", 50,
                [("slayer", winner.Figure), ("school", victor), ("other", beaten)], causes: [why], site: loser.Figure.Home);
            one.Feuds[other] = other.Feuds[one] = death;
            return;
        }
        HistoryEvent clash = Tell("event.school_clash", 35,
            [("figure", winner.Figure), ("loser", loser.Figure), ("school", victor), ("other", beaten)], causes: [why], site: loser.Figure.Home);
        Story.Bonds.Strengthen(loser.Figure, winner.Figure, Bonds.Rival, 30, clash);
    }
}
