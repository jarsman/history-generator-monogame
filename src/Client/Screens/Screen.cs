using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>Something that fills the whole window, such as the world or a menu.</summary>
public abstract class Screen
{
    public abstract Widget Root { get; }

    /// <summary>Writes every text in the language of these phrases. Called when the screen is shown, and when the language changes.</summary>
    public abstract void Translate(Phrasebook phrases);

    /// <param name="areKeysFree">Whether the screen may read the keyboard.</param>
    public virtual void Update(GameTime time, bool areKeysFree)
    {
    }
}
