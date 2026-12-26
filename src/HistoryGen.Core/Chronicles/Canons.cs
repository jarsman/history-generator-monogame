using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The books of ascension. A gifted seeker finds a new road to heaven and writes it down: the old way
/// with a gift of its own, or two ways in one. A book whose last reader is gone is lost, until someone
/// finds it again. Some were lost long before the chronicle begins.
/// </summary>
internal sealed class Canons(Chronicle story, Schools schools) : Chapter(story)
{
    /// <summary>Only a master can write one.</summary>
    private const int LeastStage = 2;

    /// <summary>Years a book lies untouched before anyone may find it.</summary>
    private const int LeastYearsLost = 5;

    private readonly CanonRules _rules = story.State.Definitions.Chronicle.Ascension.Canons;
    private readonly Pcg32 _dice = story.State.Stream("canons");
    private readonly List<Canon> _canons = [];

    /// <summary>Books that were already lost when the chronicle begins, each in a ruin.</summary>
    public void RecallLost()
    {
        Site[] ruins = [.. State.Sites.Where(s => s.IsRuined && !s.IsLair)];
        for (int i = 0; i < _rules.MostAncient && ruins.Length > 0; i++)
        {
            if (!_dice.ChancePermille(_rules.AncientPermille))
            {
                continue;
            }
            Site ruin = _dice.Pick(ruins);
            Canon canon = Make(_dice.Pick(Rules.Ascension.Ways), null, null, _dice.Pick(State.LivingRealms).Race, _dice);
            canon.FoundedEvent = Tell("event.canon_remembered", 45, [("canon", canon), ("site", ruin)], DetailsOf(canon), site: ruin);
            Lose(canon, ruin, canon.FoundedEvent);
        }
    }

    /// <summary>In some years a master with the gift for it writes a book of their own.</summary>
    public void Write(Cultivator cultivator)
    {
        Figure figure = cultivator.Figure;
        if (cultivator.Stage < LeastStage || cultivator.Talent + figure.Traits["skill_lore"] < _rules.LeastGift
            || _canons.Exists(c => c.Author == figure) || !cultivator.Dice.ChancePermille(_rules.WritePermille))
        {
            return;
        }
        Canon? old = cultivator.Canon;
        Canon canon = Make(cultivator.Way, figure, old, Story.RaceOf(figure)!, cultivator.Dice);
        (string, Subject)[] who = [("figure", figure), ("site", figure.Home!), ("canon", canon)];
        canon.FoundedEvent = Tell("event.canon_written", 60, old is null ? who : [.. who, ("old_canon", old)],
            DetailsOf(canon), [cultivator.LastEvent, old?.FoundedEvent], figure.Home);
        cultivator.Canon = canon;
        cultivator.LastEvent = canon.FoundedEvent;
        cultivator.Progress += 30;
        figure.Renown += 20;
        canon.LastReader = cultivator;
        schools.OnWriting(cultivator, canon);
    }

    public void EndYear()
    {
        Cultivator[] walking = [.. Story.Ascension.Walking.Where(c => c.Figure.IsAlive)];
        foreach (Canon canon in _canons)
        {
            if (canon.LostAt is not null)
            {
                continue;
            }
            if (walking.Where(c => Knows(c, canon)).MaxBy(c => c.Stage) is { } reader)
            {
                canon.LastReader = reader;
                continue;
            }
            Figure last = canon.LastReader!.Figure;
            HistoryEvent loss = Tell("event.canon_lost", 45, [("canon", canon), ("figure", last), ("site", last.Home!)],
                causes: [last.DeathEvent ?? canon.LastReader.LastEvent], site: last.Home);
            Lose(canon, last.Home!, loss);
        }
        SeekLost();
    }

    /// <summary>
    /// In some years someone finds a lost book. In a long history many lie lost, but the odds stop growing after
    /// a few, or nobody would set out for any other reason. No way is found more often because it has more books.
    /// </summary>
    private void SeekLost()
    {
        Canon[] lost = [.. _canons.Where(c => c.LostAt is not null && Year - c.LostYear >= LeastYearsLost)];
        if (lost.Length == 0 || !_dice.ChancePermille(_rules.FindPermille * Math.Min(lost.Length, _rules.MostSought)))
        {
            return;
        }
        Way way = _dice.Pick(lost.Select(c => c.Way).Distinct().ToArray());
        Find(_dice.Pick(lost.Where(c => c.Way == way).ToArray()));
    }

    /// <summary>Whoever reads a book also knows those it grew out of.</summary>
    private static bool Knows(Cultivator cultivator, Canon canon)
    {
        for (Entity? book = cultivator.Canon; book is not null; book = book.Parent)
        {
            if (book == canon)
            {
                return true;
            }
        }
        return false;
    }

    private static void Lose(Canon canon, Site site, HistoryEvent loss)
    {
        canon.LostAt = site;
        canon.LostYear = loss.Year;
        canon.LossEvent = loss;
    }

    /// <summary>A seeker of the same way reads on where the last reader stopped. Anyone else begins with it.</summary>
    private void Find(Canon canon)
    {
        Site site = canon.LostAt!;
        Cultivator[] seekers = [.. Story.Ascension.Walking.Where(c => c.Figure.IsAlive && c.Canon is null && c.Way == canon.Way)];
        Cultivator? seeker = seekers.Length > 0 ? _dice.Pick(seekers) : null;
        if (seeker is null && Story.Ascension.IsFull)
        {
            return;
        }
        Figure finder = seeker?.Figure ?? Story.Ascension.FindNewcomer(_dice);
        HistoryEvent find = Tell("event.canon_found", 60, [("figure", finder), ("canon", canon), ("site", site)],
            [("years", Year - canon.LostYear), ("way_key", canon.Way.Key), ("variant", canon.Author is null && canon.LastReader is null ? "ancient" : "lost")],
            [canon.LossEvent, seeker?.LastEvent], site);
        canon.LostAt = null;
        finder.Renown += 15;
        if (seeker is null)
        {
            seeker = Story.Ascension.BeginWith(canon, finder, find);
        }
        else
        {
            seeker.Canon = canon;
            seeker.LastEvent = find;
            seeker.Progress += 30;
            schools.OnWriting(seeker, canon);
        }
        canon.LastReader = seeker;
    }

    private Canon Make(Way way, Figure? author, Canon? parent, Race race, Pcg32 dice)
    {
        Way[] others = [.. Rules.Ascension.Ways.Where(w => w != way && w.DeedPermille > 0)];
        Way? second = parent?.Second ?? (dice.ChancePermille(_rules.JoinPermille) ? dice.Pick(others) : null);
        var canon = new Canon(
            State.Entities.Count + 1, way, second, dice.Pick(_rules.Gifts), State.Names.Pick("entity", dice, "faith", race.Language), author)
        {
            Parent = parent,
        };
        State.Entities.Add(canon);
        _canons.Add(canon);
        return canon;
    }

    private static (string, DbValue)[] DetailsOf(Canon canon) => canon.Second is { } second
        ? [("way_key", canon.Way.Key), ("gift_key", canon.Gift.Key), ("variant", "joined"), ("second_key", second.Key)]
        : [("way_key", canon.Way.Key), ("gift_key", canon.Gift.Key), ("variant", "single")];
}
