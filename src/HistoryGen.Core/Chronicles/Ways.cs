using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The ways to ascend. On each the seeker gathers strength by other means: alone in stillness, in
/// duels, from the blood of a town, or from the prayers of a flock. And each has its own danger.
/// </summary>
internal sealed class Ways(Chronicle story, Schools schools) : Chapter(story)
{
    public const string Sword = "way.sword";
    public const string Blood = "way.blood";
    public const string Incense = "way.incense";

    private const int MostFlock = 100;

    /// <summary>A flock this large makes the priests afraid.</summary>
    private const int LargeFlock = 40;

    /// <summary>The way that fits someone best, with some luck.</summary>
    public Way Choose(Figure figure, Pcg32 dice) =>
        Rules.Ascension.Ways.Select(w => (Way: w, Score: FitOf(figure, w) + dice.Range(0, 50))).MaxBy(w => w.Score).Way;

    public static int FitOf(Figure figure, Way way) => way.Traits.Sum(t => figure.Traits[t.Key] * t.Value) / 100;

    /// <summary>What a cultivator does in a year besides sitting still. It can end their life.</summary>
    public void Practice(Cultivator cultivator)
    {
        Follow(cultivator, cultivator.Way, 1000);
        if (cultivator.Canon?.Second is { } second && cultivator.Figure.IsAlive)
        {
            Follow(cultivator, second, 500);
        }
    }

    /// <param name="share">How much of the way they follow, in permille.</param>
    private void Follow(Cultivator cultivator, Way way, int share)
    {
        if (!cultivator.Dice.ChancePermille(way.DeedPermille * share / 1000))
        {
            return;
        }
        switch (way.Key)
        {
            case Sword:
                Duel(cultivator);
                break;
            case Blood when cultivator.Stage > 0:
                Harvest(cultivator);
                break;
            case Incense:
                Preach(cultivator);
                break;
        }
    }

    /// <summary>The best fighter around, on a path or at a court, is the next step for a sword.</summary>
    private void Duel(Cultivator cultivator)
    {
        Figure figure = cultivator.Figure;
        Pcg32 dice = cultivator.Dice;
        Figure[] opponents =
        [
            .. Story.Ascension.Walking.Where(c => c.Figure.IsAlive && c != cultivator && c != cultivator.Master && c.Master != cultivator
                && c.Stage >= cultivator.Stage && (c.School is null || c.School != cultivator.School)).Select(c => c.Figure),
            .. Story.LivingRealms.Select(r => Offices.HolderOf(r, Offices.Champion)).OfType<Figure>()
                .Where(f => f is { IsAlive: true, IsBusy: false } && f != figure && !IsRuler(f)),
        ];
        if (opponents.Length == 0)
        {
            return;
        }
        Figure other = dice.Pick(opponents);
        bool won = Story.Ascension.StrengthOf(figure) + dice.Range(0, 60) > Story.Ascension.StrengthOf(other) + dice.Range(0, 60);
        (Figure winner, Figure loser) = won ? (figure, other) : (other, figure);
        winner.Renown += 15;
        if (won)
        {
            cultivator.Progress += 25;
        }
        if (dice.ChancePermille(80 + winner.Traits["cruelty"] * 2))
        {
            HistoryEvent death = Story.Kill(loser, "event.slain_in_duel", 50, [("slayer", winner)], causes: [cultivator.LastEvent], site: other.Home);
            schools.OnKilling(winner, loser, death);
            return;
        }
        HistoryEvent duel = Tell("event.duel_fought", 30, [("figure", winner), ("loser", loser)], causes: [cultivator.LastEvent], site: other.Home);
        Story.Bonds.Strengthen(loser, winner, Bonds.Rival, 20, duel);
    }

    /// <summary>A town pays with its people. Its realm sends someone, and outlaws the school that taught this.</summary>
    private void Harvest(Cultivator cultivator)
    {
        if (Story.Wild.NearestTown(cultivator.Hermitage, Rules.Ascension.RampageReach) is not { } town || !IsLive(town.Owner))
        {
            return;
        }
        Figure figure = cultivator.Figure;
        Realm realm = town.Owner;
        int dead = Math.Max(1, Math.Min(town.TotalPopulation / 12, (cultivator.Stage + 1) * cultivator.Dice.Range(4, 16)));
        Chronicle.AddPeople(town, -dead);
        cultivator.Progress += 25;
        figure.Traits["cruelty"] = Math.Min(100, figure.Traits["cruelty"] + 10);
        HistoryEvent harvest = Tell("event.blood_harvest", 50, [("figure", figure), ("site", town), ("civ", realm)],
            [("dead", dead)], [cultivator.LastEvent], town);
        cultivator.LastEvent = harvest;
        if (cultivator.School is { } school)
        {
            schools.Ban(realm, school, harvest);
        }
        Story.Ascension.Hunt(cultivator, realm, harvest, town);
    }

    /// <summary>People bring incense to a living saint, until the priests of the gods have had enough.</summary>
    private void Preach(Cultivator cultivator)
    {
        Figure figure = cultivator.Figure;
        if (figure.Home?.Owner is not { } realm || !IsLive(realm))
        {
            return;
        }
        Pcg32 dice = cultivator.Dice;
        if (cultivator.Flock >= LargeFlock && dice.ChancePermille(realm.Devotion * 4))
        {
            Figure? priest = Offices.HolderOf(realm, Offices.HighPriest);
            cultivator.Flock = 0;
            cultivator.Progress /= 2;
            HistoryEvent scattering = Tell("event.flock_scattered", 50,
                [("figure", figure), ("civ", realm), ("faith", realm.Faith), ("site", figure.Home)], causes: [cultivator.LastEvent], site: figure.Home);
            cultivator.LastEvent = scattering;
            if (priest is { IsAlive: true })
            {
                Story.Bonds.Strengthen(figure, priest, Bonds.Rival, 40, scattering);
            }
            return;
        }
        int before = cultivator.Flock;
        cultivator.Flock = Math.Min(MostFlock, before + dice.Range(10, 25));
        cultivator.Progress += cultivator.Flock / 4;
        // Only the first who come and the day they become a crowd are worth a line.
        bool isFirst = !cultivator.HasPreached;
        cultivator.HasPreached = true;
        if (isFirst || (before < LargeFlock && cultivator.Flock >= LargeFlock))
        {
            cultivator.LastEvent = Tell("event.flock_gathered", isFirst ? 30 : 45, [("figure", figure), ("site", figure.Home), ("civ", realm)],
                [("variant", isFirst ? "first" : "crowd")], [cultivator.LastEvent], figure.Home);
        }
    }
}
