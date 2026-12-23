using HistoryGen.Core.Chronicles;

namespace Game.Fate;

/// <summary>An ending the player can aim for.</summary>
public enum Destiny
{
    /// <summary>One realm holds most of the land.</summary>
    OneCrown,

    /// <summary>Mortals sit on the thrones of the gods.</summary>
    MortalHeaven,

    /// <summary>Half of the people are gone.</summary>
    LongSilence,
}

/// <summary>When a destiny comes true, and what pushes the world towards it.</summary>
public static class Destinies
{
    private const int CrownPermille = 550;
    private const int HeavenThrones = 4;
    private const int SilencePermille = 500;

    /// <summary>0 when it is far away, 1000 when it has come true.</summary>
    public static int ProgressOf(Destiny destiny, Chronicle world)
    {
        HandOfFate fate = world.Fate;
        int permille = destiny switch
        {
            Destiny.OneCrown => fate.LargestRealmPermille() * 1000 / CrownPermille,
            Destiny.MortalHeaven => fate.ThronesTaken * 1000 / HeavenThrones,
            _ => (1000 - fate.PeoplePermille()) * 1000 / (1000 - SilencePermille),
        };
        return Math.Clamp(permille, 0, 1000);
    }

    /// <summary>1 if the push brings the destiny nearer, -1 if it leads away from it, 0 if it does neither.</summary>
    public static int EffectOf(NudgeKind push, Destiny destiny) => (push, destiny) switch
    {
        (NudgeKind.FanWar or NudgeKind.BlessHost, Destiny.OneCrown) => 1,
        (NudgeKind.SwearPeace, Destiny.OneCrown) => -1,
        (NudgeKind.GuideSeeker or NudgeKind.CallSeeker or NudgeKind.DimAltar, Destiny.MortalHeaven) => 1,
        (NudgeKind.LoosePlague or NudgeKind.BreakEarth or NudgeKind.RouseWild, Destiny.LongSilence) => 1,
        (NudgeKind.SendRain, Destiny.LongSilence) => -1,
        _ => 0,
    };
}
