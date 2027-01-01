using System.Text.Json;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Legends;

/// <summary>
/// What a writer needs to put someone before the eyes of a reader: a look, a habit, a way to speak and a thing
/// they carry. Nothing in the history depends on it. It is drawn from what the history knows of them, so the same
/// person has the same portrait in every tale, and in worlds that were made before there were portraits.
/// </summary>
public sealed partial class LegendBook
{
    private const int LooksOfAnyone = 20;
    private const int LooksOfRace = 4;

    /// <summary>For those who come after the first cards are dealt.</summary>
    private const int MoreLooks = 10;
    private const int MoreKeepsakes = 16;

    private const int HabitsOfTrait = 3;
    private const int HabitsOfSkill = 2;
    private const int SpeechesOfTrait = 4;
    private const int KeepsakesOfAnyone = 8;
    private const int KeepsakesOfUpbringing = 6;

    /// <summary>Someone this good at a thing is known for it.</summary>
    private const int Master = 90;

    private static readonly string[] Skills = ["skill_craft", "skill_lore", "skill_rule", "skill_war"];

    /// <summary>Whoever is dead by then leaves their card to someone else.</summary>
    private const int CardsReturn = 25;

    private readonly Dictionary<(int First, int More), Dictionary<int, int>> _cards = [];

    private Dictionary<int, (string Look, string Habit, string Speech, string Keepsake)>? _voicePortraits;

    /// <summary>"one eye lighter than the other; counts the ways out of every room; ...".</summary>
    public string PortraitOf(Fact figure) => IsSmallChild(figure) ? DrawPortrait(figure).Look : FillPortrait("portrait.short", figure);

    /// <summary>
    /// A look and at most two more things, without what a reader was already told of someone else. For a list of many people.
    /// </summary>
    /// <param name="told">What the reader was told of others. What is told now is added.</param>
    private string PortrayBriefly(Fact figure, HashSet<string> told)
    {
        const int MostParts = 3;
        (string look, string habit, string speech, string keepsake) = DrawPortrait(figure);
        string[] known = IsSmallChild(figure) ? [look] : [look, habit, Phrases.Fill("portrait.carries", ("keepsake", keepsake)), speech];
        string[] parts = [.. known.Where(p => !told.Contains(p)).Take(MostParts)];
        told.UnionWith(parts);
        return string.Join(Phrases["tale.note_sep"], parts);
    }

    /// <summary>Everything that a whole portrait says.</summary>
    private IEnumerable<string> PartsOf(Fact figure)
    {
        (string look, string habit, string speech, string keepsake) = DrawPortrait(figure);
        return [look, habit, speech, Phrases.Fill("portrait.carries", ("keepsake", keepsake))];
    }

    /// <summary>The portrait in sentences, with the name.</summary>
    internal string Portray(Fact figure) => Capitalize(FillPortrait("portrait.line", figure));

    private string FillPortrait(string key, Fact figure)
    {
        (string look, string habit, string speech, string keepsake) = DrawPortrait(figure);
        return Phrases.Fill(key, ("name", Display("figure", figure.Number("figure_id"))), ("look", look), ("habit", habit), ("speech", speech), ("keepsake", keepsake));
    }

    private (string Look, string Habit, string Speech, string Keepsake) DrawPortrait(Fact figure) =>
        (_voicePortraits ??= PortrayVoices()).TryGetValue(figure.Number("figure_id"), out (string, string, string, string) portrait) ? portrait : DrawAlone(figure);

    /// <summary>
    /// The voices of a novel share nothing with each other, so that a reader can tell them apart. Whoever comes later
    /// and is too like the others gets something else that suits them, and has it in every tale.
    /// </summary>
    private Dictionary<int, (string Look, string Habit, string Speech, string Keepsake)> PortrayVoices()
    {
        var portraits = new Dictionary<int, (string, string, string, string)>();
        foreach (Novel novel in FindNovels())
        {
            PortrayVoices(novel, portraits);
        }
        return portraits;
    }

    private void PortrayVoices(Novel novel, Dictionary<int, (string Look, string Habit, string Speech, string Keepsake)> portraits)
    {
        var told = new HashSet<string>();
        foreach (int voice in novel.Voices)
        {
            Fact figure = Facts.Get("figure", voice);
            (string Name, string Pole)[] traits = MarkedTraits(figure);
            string Unlike(string own, IEnumerable<string> others)
            {
                string part = told.Contains(own) ? others.Select(k => Phrases[k]).FirstOrDefault(p => !told.Contains(p)) ?? own : own;
                told.Add(part);
                return part;
            }
            // Cards that are seldom dealt, from another place for everyone.
            IEnumerable<string> Spare(string group, int first, int more) => Enumerable.Range(0, more).Select(i => $"{group}_{first + 1 + ((i + voice) % more)}");
            (string look, string habit, string speech, string keepsake) = DrawAlone(figure);
            portraits[voice] = (Unlike(look, Spare("look.any", LooksOfAnyone, MoreLooks)),
                Unlike(habit, traits.SelectMany(t => KeysOf($"habit.{t.Name}_{t.Pole}", HabitsOfTrait))),
                Unlike(speech, traits.SelectMany(t => KeysOf($"speech.{t.Name}_{t.Pole}", SpeechesOfTrait))),
                Unlike(keepsake, Spare("keepsake.any", KeepsakesOfAnyone, MoreKeepsakes)));
        }
    }

    private (string Look, string Habit, string Speech, string Keepsake) DrawAlone(Fact figure)
    {
        string race = Site.WithoutPrefix(figure.Text("race_key"));
        Pcg32 dice = DiceFor(figure);
        string Pick(string group, int count) => Phrases[$"{group}_{dice.Range(1, count)}"];

        string look = Deal(figure, [.. KeysOf("look." + race, LooksOfRace), .. KeysOf("look.any", LooksOfAnyone)],
            [.. KeysOf("look.any", LooksOfAnyone + MoreLooks).Skip(LooksOfAnyone)]);
        (string Name, string Pole)[] traits = MarkedTraits(figure);
        JsonElement values = figure.Json("traits_json");
        string? skill = Skills.Where(s => values.GetProperty(s).GetInt32() >= Master).MaxBy(s => values.GetProperty(s).GetInt32());
        // What someone is best at shows in a habit, and then their character shows in how they speak.
        bool showsSkill = skill is not null && dice.Range(1, 2) == 1;
        (string spoken, string pole) = traits[showsSkill ? 0 : 1];
        string keepsake = Deal(figure,
        [
            .. figure.TextOrNull("upbringing_key") is { } way ? KeysOf("keepsake." + Site.WithoutPrefix(way), KeepsakesOfUpbringing) : [],
            .. KeysOf("keepsake.any", KeepsakesOfAnyone),
        ], [.. KeysOf("keepsake.any", KeepsakesOfAnyone + MoreKeepsakes).Skip(KeepsakesOfAnyone)]);
        string habit = showsSkill ? Pick("habit." + skill, HabitsOfSkill) : Pick($"habit.{traits[0].Name}_{traits[0].Pole}", HabitsOfTrait);
        return (Phrases[look], habit, Pick($"speech.{spoken}_{pole}", SpeechesOfTrait), Phrases[keepsake]);
    }

    private static IEnumerable<string> KeysOf(string group, int count) => Enumerable.Range(1, count).Select(i => $"{group}_{i}");

    /// <summary>One of some cards that are shuffled for each people of a realm. When the first ones are gone, there are more.</summary>
    private string Deal(Fact figure, string[] cards, string[] more)
    {
        var dice = new Pcg32((ulong)(figure.NumberOrNull("entity_id") ?? 0), (ulong)cards.Length);
        void Shuffle(string[] some)
        {
            for (int i = some.Length - 1; i > 0; i--)
            {
                int other = dice.Range(0, i);
                (some[i], some[other]) = (some[other], some[i]);
            }
        }
        Shuffle(cards);
        Shuffle(more);
        if (!_cards.TryGetValue((cards.Length, more.Length), out Dictionary<int, int>? places))
        {
            _cards[(cards.Length, more.Length)] = places = FindPlaces(cards.Length, more.Length);
        }
        return ((string[])[.. cards, .. more])[places[figure.Number("figure_id")]];
    }

    /// <summary>
    /// Which card everyone gets among their own people in their realm. Those who held an office come first, so that
    /// people who meet at a court are seldom alike.
    /// </summary>
    private Dictionary<int, int> FindPlaces(int first, int more)
    {
        HashSet<int> known = [.. Facts["position_held"].Select(p => p.Number("figure_id"))];
        var places = new Dictionary<int, int>();
        foreach (IGrouping<(int?, string), Fact> people in Facts["figure"].Where(f => !Facts.IsBeast(f)).GroupBy(f => (f.NumberOrNull("entity_id"), f.Text("race_key"))))
        {
            var holders = new Fact[first];
            (int dealt, int extra) = (0, 0);
            foreach (Fact figure in people.OrderBy(f => !known.Contains(f.Number("figure_id"))).ThenBy(f => f.Number("figure_id")))
            {
                int card = dealt++ % first;
                bool isFree = holders[card] is null || holders[card].NumberOrNull("death_year") < CardsReturn;
                if (isFree)
                {
                    holders[card] = figure;
                }
                places[figure.Number("figure_id")] = isFree ? card : first + (extra++ % more);
            }
        }
        return places;
    }

    /// <summary>The traits of someone, the one that is furthest from the middle first.</summary>
    private static (string Name, string Pole)[] MarkedTraits(Fact figure)
    {
        const int Middle = 50;
        JsonElement values = figure.Json("traits_json");
        return [.. Traits.Select(t => (Name: t, Value: values.GetProperty(t).GetInt32())).OrderByDescending(t => Math.Abs(t.Value - Middle))
            .Select(t => (t.Name, t.Value >= Middle ? "high" : "low"))];
    }

    private static Pcg32 DiceFor(Fact figure)
    {
        ulong state = (ulong)figure.Number("figure_id");
        foreach (char letter in figure.Text("name_slots"))
        {
            state = unchecked((state * 31) + letter);
        }
        return new Pcg32(state, unchecked((ulong)figure.Number("birth_year")));
    }
}
