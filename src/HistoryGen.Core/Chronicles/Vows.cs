using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The one thing somebody wants for the rest of their life. It is born from what was done to them,
/// lasts for years, costs them something, and ends: kept, lost, or let go. A goal can come and go;
/// a vow is made once in a life.
/// </summary>
internal sealed class Vows(Chronicle story) : Chapter(story)
{
    private const int AvengePermille = 450;
    private const int PeacePermille = 400;
    private const int ReturnPermille = 400;
    private const int PricePermille = 160;

    /// <summary>Whoever is crueller than this does not spare, and looks for a way that is not a fair fight.</summary>
    private const int Cruel = 60;

    /// <summary>What someone learns in each year of waiting for an enemy, and at most.</summary>
    private const int SkillOfYear = 3;
    private const int MostSkill = 30;

    /// <summary>A friendship at least this strong can break over a vow.</summary>
    private const int CloseFriend = 25;

    /// <summary>Two realms that think this well of each other need nobody to go between them.</summary>
    private const int GoodStanding = 20;
    private const int YearsForPeace = 4;

    private readonly Dictionary<Figure, Pcg32> _dice = [];

    // How a vow is born.

    /// <summary>The next of kin of someone who was killed may swear to answer it.</summary>
    public void OnDeath(Figure dead, HistoryEvent death)
    {
        switch (death.Type)
        {
            case "event.slain_in_duel" or "event.guest_slain" or "event.slain_in_feud" when PartyIn<Figure>(death, "slayer") is { } slayer:
                SwearRevenge(dead, slayer, death);
                break;
            case "event.usurpation" when PartyIn<Figure>(death, "usurper") is { } usurper:
                SwearRevenge(dead, usurper, death);
                break;
            case "event.executed" when PartyIn<Realm>(death, "civ") is { } realm && IsLive(realm):
                SwearRevenge(dead, Regents.VoiceOf(realm), death);
                break;
            case "event.died_in_battle" when PartyIn<Realm>(death, "enemy") is { } enemy && IsLive(enemy):
                SwearPeace(dead, enemy, death);
                break;
        }
    }

    /// <summary>A murder is answered only when people know whose it was.</summary>
    public void OnMurderKnown(Figure dead, Figure murderer, HistoryEvent discovery) => SwearRevenge(dead, murderer, dead.DeathEvent!, discovery);

    /// <summary>Someone cast out may want nothing more than to come home.</summary>
    public void OnExile(Realm realm, Figure figure, HistoryEvent exile)
    {
        // Who wants the throne has another way home in mind.
        if (!CanSwear(figure) || figure.Goal?.Key == "goal.rule" || !DiceOf(figure).ChancePermille(ReturnPermille))
        {
            return;
        }
        HistoryEvent oath = Tell("event.vow", 45, [("figure", figure), ("civ", realm)],
            [("variant", figure.Traits["cruelty"] >= 50 ? "return_proud" : "return"), ("goal_key", "goal.return")], [exile], figure.Home);
        figure.Vow = new Vow(Wish.Return, realm, oath) { Realm = realm, Judge = Regents.VoiceOf(realm), IsProud = figure.Traits["cruelty"] >= 50 };
    }

    private void SwearRevenge(Figure dead, Figure killer, HistoryEvent death, HistoryEvent? discovery = null)
    {
        if (!killer.IsAlive || Story.RaceOf(killer) is null)
        {
            return;
        }
        if (KinOf(dead).Where(k => k != killer && CanSwear(k) && k.Goal?.Key != "goal.avenge")
            .MaxBy(k => k.Traits["bravery"] + k.Traits["ambition"]) is not { } avenger || !DiceOf(avenger).ChancePermille(AvengePermille))
        {
            return;
        }
        HistoryEvent oath = Tell("event.vow", 45, [("figure", avenger), ("slain", dead), ("target", killer)],
            [("variant", Story.IsAdult(avenger) ? "avenge" : "avenge_child"), ("goal_key", "goal.avenge")], discovery is null ? [death] : [death, discovery], avenger.Home);
        avenger.Vow = new Vow(Wish.Avenge, killer, oath) { Realm = avenger.Realm };
        Story.Bonds.Strengthen(avenger, killer, Bonds.Rival, 80, oath);
    }

    private void SwearPeace(Figure dead, Realm enemy, HistoryEvent death)
    {
        if (KinOf(dead).Where(k => CanSwear(k) && IsLive(k.Realm) && k.Realm != enemy && !k.IsExiled && k.Goal?.Key != "goal.avenge" && k.Traits["cruelty"] < 50)
            .MinBy(k => k.Traits["cruelty"]) is not { } mourner || !DiceOf(mourner).ChancePermille(PeacePermille))
        {
            return;
        }
        Realm home = mourner.Realm!;
        HistoryEvent oath = Tell("event.vow", 45, [("figure", mourner), ("slain", dead), ("civ", home), ("to", enemy)],
            [("variant", "peace"), ("goal_key", "goal.peace")], [death], mourner.Home);
        mourner.Vow = new Vow(Wish.Peace, enemy, oath) { Realm = home };
    }

    /// <summary>A vow is made once in a life. Children may make one, but not infants.</summary>
    private bool CanSwear(Figure figure) => figure is { IsAlive: true, Vow: null, IsRecluse: false }
        && Story.RaceOf(figure) is { } race && Story.AgeOf(figure) * 3 >= race.MaturityAge;

    /// <summary>The living spouse, children, parents, brothers and sisters.</summary>
    private Figure[] KinOf(Figure figure)
    {
        Figure[] parents = [.. State.Links.Where(l => l.Figure == figure && l.Type == "link.parent").Select(l => l.Other)];
        return
        [
            .. State.Links.Where(l => (l.Figure == figure && l.EndYear is null && l.Type is "link.child" or "link.parent" or "link.spouse")
                    || (l.Type == "link.child" && parents.Contains(l.Figure)))
                .Select(l => l.Other).Where(f => f != figure && f.IsAlive).Distinct().OrderBy(f => f.Id),
        ];
    }

    // What becomes of it.

    public void EndYear()
    {
        foreach (Figure figure in Story.Living.ToArray())
        {
            if (figure is not { IsAlive: true, IsBusy: false, IsRecluse: false, Vow: { IsOpen: true } vow } || vow.Oath.Year == Year)
            {
                continue;
            }
            switch (vow.Wish)
            {
                case Wish.Avenge:
                    SeekEnemy(figure, vow, (Figure)vow.Target);
                    break;
                case Wish.Return:
                    SeekHome(figure, vow, (Realm)vow.Target);
                    break;
                case Wish.Peace:
                    SeekPeace(figure, vow, vow.Realm!, (Realm)vow.Target);
                    break;
            }
        }
    }

    // Revenge.

    private void SeekEnemy(Figure figure, Vow vow, Figure enemy)
    {
        if (!enemy.IsAlive)
        {
            End(figure, vow, "event.vow_lost", "robbed", [("target", enemy)], enemy.DeathEvent);
            return;
        }
        if (!Story.IsAdult(figure))
        {
            return;
        }
        Pcg32 dice = DiceOf(figure);
        PayFor(figure, vow, dice);
        if (figure.Traits["cruelty"] < Cruel && Story.Court.ChildrenOf(figure).LastOrDefault(c => !Story.IsAdult(c)) is { } child && dice.ChancePermille(90))
        {
            End(figure, vow, "event.vow_left", "child", [("target", enemy), ("child", child)]);
            return;
        }
        if (Story.RaceOf(figure) is { } race && Story.AgeOf(figure) * 10 > race.Lifespan.Low * 8 && dice.ChancePermille(100))
        {
            End(figure, vow, "event.vow_left", "old", [("target", enemy)]);
            return;
        }
        if (IsRuler(figure) && IsLive(enemy.Realm))
        {
            if (enemy.Realm != figure.Realm)
            {
                // What a ruler cannot forgive, an army has to answer.
                figure.Realm!.Grudges[enemy.Realm] = new Grudge("cause.revenge", vow.Oath);
            }
            else if (!enemy.IsExiled)
            {
                HistoryEvent sentence = Story.Kill(enemy, "event.executed", 55, [("civ", figure.Realm!)], [("cause_key", "cause.old_blood")], [vow.Oath], figure.Realm!.Capital);
                End(figure, vow, "event.vow_kept", "avenge", [("target", enemy)], sentence);
            }
            return;
        }
        if (figure.IsHandless || !dice.ChancePermille(Math.Min(100 + (Year - vow.Oath.Year) * 20, 400)))
        {
            return;
        }
        int distance = figure.Home is { } from && enemy.Home is { } to ? RealmPlacement.SquareRoot(from.SquaredDistanceTo(to)) : 0;
        Story.Send(figure, 1 + distance / 10 + dice.Range(0, 4), () => Meet(figure, vow, enemy));
    }

    /// <summary>They stand before each other at last. One of them may die, or the hand may stop.</summary>
    private void Meet(Figure figure, Vow vow, Figure enemy)
    {
        if (!enemy.IsAlive || !vow.IsOpen)
        {
            return;
        }
        Pcg32 dice = DiceOf(figure);
        int importance = IsRuler(enemy) ? 70 : 60;
        if (figure.Traits["cruelty"] >= Cruel && dice.ChancePermille(500))
        {
            HistoryEvent murder = Story.Kill(enemy, "event.murdered", importance, [("murderer", figure)], causes: [vow.Oath]);
            Story.Secrets.OnMurder(figure, enemy, murder);
            End(figure, vow, "event.vow_kept", "avenge", [("target", enemy)], murder);
            return;
        }
        int Strength(Figure f) => f.Traits["skill_war"] + (f.Traits["bravery"] / 3) + dice.Range(0, 100);
        int own = Strength(figure) + Math.Min((Year - vow.Oath.Year) * SkillOfYear, MostSkill);
        if (own <= Strength(enemy))
        {
            if (dice.ChancePermille(600))
            {
                Story.Kill(figure, "event.slain_in_duel", 55, [("slayer", enemy)], causes: [vow.Oath], site: enemy.Home);
                return;
            }
            Tell("event.duel_fought", 35, [("figure", enemy), ("loser", figure)], causes: [vow.Oath], site: enemy.Home);
            return;
        }
        if (figure.Traits["cruelty"] < 50 && dice.ChancePermille(400))
        {
            End(figure, vow, "event.vow_left", "spared", [("target", enemy)]);
            Story.Bonds.Strengthen(figure, enemy, Bonds.Friend, 15, vow.End);
            return;
        }
        HistoryEvent duel = Story.Kill(enemy, "event.slain_in_duel", importance, [("slayer", figure)], causes: [vow.Oath], site: enemy.Home);
        End(figure, vow, "event.vow_kept", "avenge", [("target", enemy)], duel);
    }

    // The way home.

    private void SeekHome(Figure figure, Vow vow, Realm home)
    {
        if (!IsLive(home))
        {
            End(figure, vow, "event.vow_lost", "fallen", [("civ", home)], home.EndedEvent);
            return;
        }
        if (figure.Realm == home && !figure.IsExiled)
        {
            // The throne, or someone else, has already opened the door.
            End(figure, vow, "event.vow_kept", vow.IsProud ? "return_proud" : "return", [("civ", home)], figure.CrownedEvent);
            return;
        }
        Pcg32 dice = DiceOf(figure);
        if (figure.Realm != home && IsLive(figure.Realm) && (IsRuler(figure) || (figure.HasFled && Year - vow.Oath.Year >= 8 && dice.ChancePermille(figure.Spouse is null ? 60 : 120))))
        {
            End(figure, vow, "event.vow_left", vow.IsProud ? "settled_proud" : "settled", [("civ", figure.Realm), ("from", home)]);
            return;
        }
        PayFor(figure, vow, dice);
        if (dice.ChancePermille(150))
        {
            Story.Send(figure, dice.Range(1, 5), () => AskToReturn(figure, vow, home));
        }
    }

    private void AskToReturn(Figure figure, Vow vow, Realm home)
    {
        if (!IsLive(home) || !vow.IsOpen || IsRuler(figure) || (figure.Realm == home && !figure.IsExiled))
        {
            return;
        }
        Figure ruler = Regents.VoiceOf(home);
        if (!ruler.IsAlive || ruler == figure)
        {
            return;
        }
        Pcg32 dice = DiceOf(figure);
        // Another ruler has less to forgive.
        int odds = 300 + (ruler == vow.Judge ? 0 : 300) + (Bonds.FriendshipOf(ruler, figure) - Bonds.RivalryOf(ruler, figure)) * 4 - ruler.Traits["cruelty"] * 2;
        if (dice.ChancePermille(Math.Clamp(odds, 60, 850)))
        {
            Story.Offices.Vacate(figure);
            (figure.Realm, figure.Home) = (home, home.Capital);
            (figure.IsExiled, figure.HasFled) = (false, false);
            figure.BanishedBy.Remove(home);
            End(figure, vow, "event.vow_kept", vow.IsProud ? "return_proud" : ruler == vow.Judge ? "return_forgiven" : "return", [("ruler", ruler), ("civ", home)]);
            Story.Bonds.Strengthen(ruler, figure, Bonds.Friend, 25, vow.End);
            return;
        }
        if (ruler.Traits["cruelty"] >= 65 && dice.ChancePermille(300))
        {
            Story.Kill(figure, "event.executed", 50, [("civ", home)], [("cause_key", "cause.came_back")], [vow.Oath], home.Capital);
            return;
        }
        Tell("event.vow_refused", 35, [("figure", figure), ("ruler", ruler), ("civ", home)], causes: [vow.Oath], site: home.Capital);
    }

    // Peace.

    private void SeekPeace(Figure figure, Vow vow, Realm home, Realm other)
    {
        Realm? fallen = !IsLive(home) ? home : !IsLive(other) ? other : null;
        if (fallen is not null)
        {
            End(figure, vow, "event.vow_lost", "no_peace", [("civ", fallen)], fallen.EndedEvent);
            return;
        }
        Pcg32 dice = DiceOf(figure);
        if (Story.War.AreAtWar(home, other))
        {
            // The war in which they swore does not count against them, only the next one.
            if (vow.HasSeenPeace && dice.ChancePermille(300))
            {
                End(figure, vow, "event.vow_left", "weary", [("civ", home), ("to", other)]);
            }
            return;
        }
        vow.HasSeenPeace = true;
        if (!Story.IsAdult(figure) || Story.RelationOf(home, other) is not { } relation)
        {
            return;
        }
        PayFor(figure, vow, dice);
        int gain = 3 + (figure.Traits["skill_rule"] + figure.Traits["skill_lore"]) / 40;
        relation.Usual = Math.Min(100, relation.Usual + (IsRuler(figure) ? gain * 2 : gain));
        Story.ShiftStanding(home, other, gain);
        if (Year - vow.Oath.Year < YearsForPeace || relation.Standing < GoodStanding || !dice.ChancePermille(300))
        {
            return;
        }
        home.Grudges.Remove(other);
        other.Grudges.Remove(home);
        Story.ShiftStanding(home, other, 20);
        End(figure, vow, "event.vow_kept", "peace", [("civ", home), ("to", other)]);
        figure.Renown += 25;
    }

    // What it costs.

    /// <summary>Once, a vow takes something from the one who made it.</summary>
    private void PayFor(Figure figure, Vow vow, Pcg32 dice)
    {
        if (vow.Price is not null || Year - vow.Oath.Year < 2 || !Story.IsAdult(figure) || !dice.ChancePermille(PricePermille))
        {
            return;
        }
        if (figure.Office is { } office && figure.Realm is { } realm)
        {
            vow.Price = Tell("event.vow_price", 35, [("figure", figure), ("civ", realm)], [("variant", "office"), ("position_key", office)], [vow.Oath], realm.Capital);
            Story.Offices.Vacate(figure);
        }
        else if (Bonds.BestFriendOf(figure) is { } friend && friend != vow.Target && Bonds.FriendshipOf(figure, friend) >= CloseFriend)
        {
            vow.Price = Tell("event.vow_price", 35, [("figure", figure), ("other", friend)], [("variant", "friend")], [vow.Oath], figure.Home);
            Story.Bonds.Strengthen(figure, friend, Bonds.Rival, 20, vow.Price);
        }
        else if (Story.Court.ChildrenOf(figure).FirstOrDefault(c => c != vow.Target) is { } child)
        {
            vow.Price = Tell("event.vow_price", 35, [("figure", figure), ("other", child)], [("variant", "child")], [vow.Oath], figure.Home);
            Story.Bonds.Strengthen(figure, child, Bonds.Rival, 20, vow.Price);
        }
        else if (figure.Spouse is { } spouse && spouse != vow.Target)
        {
            vow.Price = Tell("event.vow_price", 35, [("figure", figure), ("other", spouse)], [("variant", "spouse")], [vow.Oath], figure.Home);
        }
    }

    private void End(Figure figure, Vow vow, string type, string how, (string, Subject)[] others, HistoryEvent? cause = null) =>
        vow.End = Tell(type, 50, [("figure", figure), .. others], [("variant", how)], [vow.Oath, vow.Price, cause], figure.Home);

    /// <summary>Their own dice, so that a vow does not change what else someone does.</summary>
    private Pcg32 DiceOf(Figure figure)
    {
        if (!_dice.TryGetValue(figure, out Pcg32? dice))
        {
            _dice[figure] = dice = State.Stream("chronicle_vow", figure.Id);
        }
        return dice;
    }

    private static T? PartyIn<T>(HistoryEvent e, string role) where T : Subject =>
        e.Participants.Where(p => p.Role == role).Select(p => p.Subject).OfType<T>().FirstOrDefault();
}
