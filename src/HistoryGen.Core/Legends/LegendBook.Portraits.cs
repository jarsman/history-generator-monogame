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
    private const int HabitsOfTrait = 3;
    private const int HabitsOfSkill = 2;
    private const int SpeechesOfTrait = 2;
    private const int KeepsakesOfAnyone = 8;
    private const int KeepsakesOfUpbringing = 6;

    /// <summary>Someone this good at a thing is known for it.</summary>
    private const int Master = 90;

    private static readonly string[] Skills = ["skill_craft", "skill_lore", "skill_rule", "skill_war"];

    private Dictionary<int, int>? _places;

    /// <summary>
    /// The place of everyone among their own people in their realm, those who held an office first. Looks and
    /// keepsakes are dealt out like cards by it, so that people who meet are seldom alike.
    /// </summary>
    private Dictionary<int, int> Places => _places ??= FindPlaces();

    /// <summary>"one eye lighter than the other; counts the ways out of every room; ...".</summary>
    public string PortraitOf(Fact figure) => FillPortrait("portrait.short", figure);

    /// <summary>The portrait in sentences, with the name.</summary>
    internal string Portray(Fact figure) => Capitalize(FillPortrait("portrait.line", figure));

    private string FillPortrait(string key, Fact figure)
    {
        string race = Site.WithoutPrefix(figure.Text("race_id"));
        Pcg32 dice = DiceFor(figure);
        string Pick(string group, int count) => Phrases[$"{group}_{dice.Range(1, count)}"];

        string look = Deal(figure, [.. KeysOf("look." + race, LooksOfRace), .. KeysOf("look.any", LooksOfAnyone)]);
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
        ]);
        return Phrases.Fill(key,
            ("name", Display("figure", figure.Number("figure_id"))),
            ("look", Phrases[look]),
            ("habit", showsSkill ? Pick("habit." + skill, HabitsOfSkill) : Pick($"habit.{traits[0].Name}_{traits[0].Pole}", HabitsOfTrait)),
            ("speech", Pick($"speech.{spoken}_{pole}", SpeechesOfTrait)),
            ("keepsake", Phrases[keepsake]));
    }

    private static IEnumerable<string> KeysOf(string group, int count) => Enumerable.Range(1, count).Select(i => $"{group}_{i}");

    /// <summary>One of some cards that are shuffled for each people of a realm.</summary>
    private string Deal(Fact figure, string[] cards)
    {
        var dice = new Pcg32((ulong)(figure.NumberOrNull("entity_id") ?? 0), (ulong)cards.Length);
        for (int i = cards.Length - 1; i > 0; i--)
        {
            int other = dice.Range(0, i);
            (cards[i], cards[other]) = (cards[other], cards[i]);
        }
        return cards[Places[figure.Number("figure_id")] % cards.Length];
    }

    private Dictionary<int, int> FindPlaces()
    {
        HashSet<int> known = [.. Facts["position_held"].Select(p => p.Number("figure_id"))];
        return Facts["figure"].Where(f => !Facts.IsBeast(f)).GroupBy(f => (f.NumberOrNull("entity_id"), f.Text("race_id")))
            .SelectMany(g => g.Select(f => f.Number("figure_id")).OrderBy(f => !known.Contains(f)).ThenBy(f => f).Select((f, i) => (Id: f, Place: i)))
            .ToDictionary(f => f.Id, f => f.Place);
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
