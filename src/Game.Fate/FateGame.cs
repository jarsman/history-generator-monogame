using HistoryGen.Core.Chronicles;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace Game.Fate;

/// <summary>How a world ended.</summary>
/// <param name="Destiny">The destiny that came true, or null if none did: the Unwritten Age.</param>
public sealed record Ending(Destiny? Destiny, int Year);

/// <summary>The answer to one crossroads. A world is its seed and these.</summary>
/// <param name="Drawn">The month in which the cards were drawn.</param>
/// <param name="Redraws">How often the player asked for other cards.</param>
/// <param name="Answered">The month of the answer.</param>
/// <param name="Card">The index of the card, or null for "let it be".</param>
public readonly record struct Answer(int Drawn, int Redraws, int Answered, int? Card);

/// <summary>
/// A world that runs by itself. Every five years it reaches a crossroads, where the
/// player may push it. Up to four crossroads wait for an answer; then the world waits too.
/// It ends when a destiny comes true, or after 200 years.
/// </summary>
/// <remarks>The rules only: nothing here draws, saves or knows the time of day.</remarks>
public sealed class FateGame
{
    /// <summary>Raise it whenever the same answers give another history than before. Older saves cannot go on then.</summary>
    public const int RulesVersion = 1;

    public const int LastYear = 200;
    public const int YearsBetweenCrossroads = 5;
    public const int MostWaiting = 4;
    public const int CardsAtCrossroads = 3;

    /// <summary>How often one crossroads may be redrawn. Kept well under 1000 so the draw streams never collide (see Draw).</summary>
    public const int MostRedraws = 99;

    private static readonly NudgeKind[] Kinds = Enum.GetValues<NudgeKind>();

    private readonly List<Answer> _answers = [];
    private Nudge[]? _cards;
    private int _drawn;
    private int _redraws;

    /// <param name="past">A world with a backstory and no chronicle yet.</param>
    /// <param name="aim">What the player hopes for. It changes nothing in the world.</param>
    public FateGame(HistoryState past, Destiny aim)
    {
        Seed = past.Map.Settings.Seed;
        Aim = aim;
        World = new Chronicle(past);
    }

    public Chronicle World { get; }

    public Destiny Aim { get; }

    public long Seed { get; }

    /// <summary>Months since the start.</summary>
    public int Months { get; private set; }

    /// <summary>Crossroads without an answer.</summary>
    public int Waiting { get; private set; }

    /// <summary>The player wants no part in it: crossroads pass by and the world never waits.</summary>
    public bool LetsWorldDecide { get; set; }

    public Ending? Ending { get; private set; }

    public bool HasEnded => Ending is not null;

    /// <summary>True while the world waits for an answer.</summary>
    public bool IsHeld => !LetsWorldDecide && Waiting >= MostWaiting;

    public IReadOnlyList<Answer> Answers => _answers;

    /// <summary>
    /// The cards of the oldest crossroads. They stay the same until it is answered,
    /// unless one of them makes no sense any more. Empty if no crossroads waits.
    /// </summary>
    public IReadOnlyList<Nudge> Cards()
    {
        if (Waiting == 0 || HasEnded)
        {
            return [];
        }
        if (_cards is null || !Array.TrueForAll(_cards, World.Fate.IsPossible))
        {
            Draw();
        }
        return _cards!;
    }

    /// <summary>Other cards for the same crossroads, up to <see cref="MostRedraws"/> times.</summary>
    public IReadOnlyList<Nudge> Redraw()
    {
        if (Waiting == 0 || HasEnded)
        {
            throw new InvalidOperationException("No crossroads waits.");
        }
        if (_redraws >= MostRedraws)
        {
            throw new InvalidOperationException("This crossroads has been redrawn enough.");
        }
        _redraws++;
        Draw();
        return _cards!;
    }

    /// <summary>Plays one of the cards.</summary>
    /// <returns>The event of the push. Those after it in the history came of it at once.</returns>
    public HistoryEvent Choose(int card)
    {
        IReadOnlyList<Nudge> cards = Cards();
        ArgumentOutOfRangeException.ThrowIfNegative(card);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(card, cards.Count);
        HistoryEvent push = World.Fate.Push(cards[card]);
        Pass(card);
        return push;
    }

    /// <summary>Leaves the crossroads to the world.</summary>
    public void LetItBe()
    {
        if (Waiting == 0 || HasEnded)
        {
            throw new InvalidOperationException("No crossroads waits.");
        }
        Pass(null);
    }

    /// <summary>One more month, unless the world has ended or waits for the player.</summary>
    /// <returns>False if no time passed.</returns>
    public bool Advance()
    {
        if (HasEnded || IsHeld)
        {
            return false;
        }
        World.Advance();
        Months++;
        if (Months % 12 == 0)
        {
            EndYear();
        }
        return true;
    }

    /// <summary>Plays a saved game again up to the month it was saved in.</summary>
    /// <param name="past">The same backstory, made anew.</param>
    /// <param name="letsWorldDecide">Whether the player let the world decide when it was saved.</param>
    public static FateGame Replay(
        HistoryState past, Destiny aim, IEnumerable<Answer> answers, int months, bool letsWorldDecide = false)
    {
        // The world must not wait for answers that are not given yet.
        var game = new FateGame(past, aim) { LetsWorldDecide = true };
        foreach (Answer answer in answers)
        {
            game.AdvanceTo(answer.Drawn);
            game._redraws = answer.Redraws;
            game.Draw();
            game.AdvanceTo(answer.Answered);
            if (answer.Card is { } card)
            {
                game.World.Fate.Push(game._cards![card]);
            }
            game.Pass(answer.Card);
        }
        game.AdvanceTo(months);
        game.LetsWorldDecide = letsWorldDecide;
        return game;
    }

    private void AdvanceTo(int month)
    {
        while (Months < month)
        {
            if (!Advance())
            {
                throw new InvalidOperationException("These answers belong to another world.");
            }
        }
    }

    private void EndYear()
    {
        foreach (Destiny destiny in Enum.GetValues<Destiny>())
        {
            if (Destinies.ProgressOf(destiny, World) >= 1000)
            {
                Ending = new Ending(destiny, World.Year);
                return;
            }
        }
        if (World.Year >= LastYear)
        {
            Ending = new Ending(null, World.Year);
        }
        else if (World.Year % YearsBetweenCrossroads == 0)
        {
            Waiting = Math.Min(MostWaiting, Waiting + 1);
        }
    }

    private void Pass(int? card)
    {
        _answers.Add(new Answer(_cards is null ? Months : _drawn, _redraws, Months, card));
        Waiting--;
        _cards = null;
        _redraws = 0;
    }

    /// <summary>
    /// The cards depend only on the world as it is now, on which crossroads this is and
    /// on the redraws. The world does not notice that they are drawn.
    /// </summary>
    private void Draw()
    {
        // Each crossroads owns a block of 1000 stream ids; MostRedraws keeps the redraws inside it.
        Pcg32 dice = SeedStreams.Stream(Seed, "fate_cards", _answers.Count * 1000L + _redraws);
        List<NudgeKind> left = [.. Kinds];
        var cards = new List<Nudge>();
        while (cards.Count < CardsAtCrossroads && left.Count > 0)
        {
            NudgeKind kind = dice.Pick(left);
            left.Remove(kind);
            if (World.Fate.Find(kind, dice) is { } card)
            {
                cards.Add(card);
            }
        }
        _cards = [.. cards];
        _drawn = Months;
    }
}
