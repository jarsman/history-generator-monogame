using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Game.Fate;

/// <summary>
/// A game that can go on later. It holds no world, only what makes the same one again:
/// the seed and the answers.
/// </summary>
/// <param name="Rules">The version of the rules. Under others, the same answers would tell another history.</param>
/// <param name="Months">How far the world has come.</param>
/// <param name="PlayedUntil">The moment up to which the world was played, in milliseconds since 1970.</param>
/// <param name="TimePerMonth">The pace, as in <see cref="WorldClock"/>.</param>
/// <param name="IsPaused">The player stopped the clock, so the time away does not count.</param>
/// <param name="HasEnded">For the start screen, which does not play the world to find out.</param>
public sealed record FateSave(
    string Rules,
    long Seed,
    Destiny Aim,
    IReadOnlyList<Answer> Answers,
    int Months,
    bool LetsWorldDecide,
    long PlayedUntil,
    int TimePerMonth,
    bool IsPaused,
    bool HasEnded)
{
    public static FateSave Of(FateGame game, WorldClock clock, bool isPaused, string rules) => new(
        rules, game.Seed, game.Aim, [.. game.Answers], game.Months, game.LetsWorldDecide,
        clock.PlayedUntil, clock.TimePerMonth, isPaused, game.HasEnded);

    public string ToText() => new JsonObject
    {
        ["rules"] = Rules,
        ["seed"] = Seed.ToString(CultureInfo.InvariantCulture), // too large for a number in some JSON readers
        ["aim"] = (int)Aim,
        ["months"] = Months,
        ["lets_world_decide"] = LetsWorldDecide,
        ["played_until"] = PlayedUntil,
        ["time_per_month"] = TimePerMonth,
        ["is_paused"] = IsPaused,
        ["has_ended"] = HasEnded,
        // Each as [drawn, redraws, answered, card], with -1 for "let it be".
        ["answers"] = new JsonArray([.. Answers.Select(a => (JsonNode)new JsonArray(a.Drawn, a.Redraws, a.Answered, a.Card ?? -1))]),
    }.ToJsonString();

    /// <returns>Null if the text is no save, for example because it was cut off.</returns>
    public static FateSave? Parse(string text)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(text);
            JsonElement save = document.RootElement;
            var aim = (Destiny)save.GetProperty("aim").GetInt32();
            int timePerMonth = save.GetProperty("time_per_month").GetInt32();
            if (!Enum.IsDefined(aim) || timePerMonth <= 0)
            {
                return null;
            }
            return new FateSave(
                save.GetProperty("rules").GetString() ?? "",
                long.Parse(save.GetProperty("seed").GetString() ?? "", CultureInfo.InvariantCulture),
                aim,
                [.. save.GetProperty("answers").EnumerateArray().Select(a => new Answer(
                    a[0].GetInt32(), a[1].GetInt32(), a[2].GetInt32(), a[3].GetInt32() is >= 0 and var card ? card : null))],
                save.GetProperty("months").GetInt32(),
                save.GetProperty("lets_world_decide").GetBoolean(),
                save.GetProperty("played_until").GetInt64(),
                timePerMonth,
                save.GetProperty("is_paused").GetBoolean(),
                save.GetProperty("has_ended").GetBoolean());
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException
            or OverflowException or IndexOutOfRangeException)
        {
            return null;
        }
    }
}
