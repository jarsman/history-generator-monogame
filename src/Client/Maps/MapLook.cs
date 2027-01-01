using Microsoft.Xna.Framework;

namespace Client.Maps;

/// <summary>How a map is drawn. The colours of the land itself are in <see cref="MapPainter"/>.</summary>
public sealed record MapLook
{
    /// <summary>The look of every map that is drawn from now on.</summary>
    public static MapLook Now { get; set; } = new();

    /// <summary>Whether it looks drawn with a pen on old paper: tinted edges of realms, and land in the colour of the paper.</summary>
    public bool IsInked { get; init; }

    /// <summary>Whether an inked map has lines along the coast, dashed borders, hatched mountains, a compass and a serpent.</summary>
    public bool IsDetailed { get; init; }

    /// <summary>How many of the trees and hills are drawn, from 0 to 1.</summary>
    public float SignShare { get; init; } = 1f;

    /// <summary>How far apart the signs of towns, ruins and lairs are at least, in pixels. The lesser ones come as the map gets larger. 0 draws all.</summary>
    public float MarkerRoom { get; init; }

    /// <summary>Behind names and numbers. An inked map has its land in this colour too.</summary>
    public Color Paper { get; init; } = new(0xfb, 0xf8, 0xf1);

    public Color Ink { get; init; } = new(0x2b, 0x2a, 0x33);

    /// <summary>Beside the map.</summary>
    public Color Around { get; init; } = new(18, 15, 24);

    /// <summary>The sea near the coast, the open sea and the deep. Lakes are as the first.</summary>
    public IReadOnlyList<Color> Sea { get; init; } = [MapPainter.Shallows, new(0x90, 0xba, 0xc8), new(0x83, 0xb0, 0xc1)];

    public Color Coast { get; init; } = new(0x4d, 0x7d, 0x92);

    public Color River { get; init; } = new(0x5c, 0x94, 0xab);

    public Color Border { get; init; } = new(0x6a, 0x3f, 0x38);

    /// <summary>The names of realms. As the borders, to tell a realm from a town.</summary>
    public Color Realm { get; init; } = new(0x6a, 0x2f, 0x28);
}
