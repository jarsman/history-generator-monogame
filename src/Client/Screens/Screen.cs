using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>Something that fills the whole window, such as the world or a menu.</summary>
/// <remarks>The game disposes of a screen when another takes its place, as its maps and plans hold much memory of the graphics card.</remarks>
public abstract class Screen : IDisposable
{
    public abstract Widget Root { get; }

    /// <summary>Draws the maps and plans on this screen as pictures. Called before anything is on the screen, as some devices would lose that.</summary>
    public virtual void DrawAside()
    {
    }

    /// <summary>The least height in units that an upright window needs. In a lower one everything is drawn smaller.</summary>
    public virtual int UprightHeight => 760;

    /// <summary>Whether <see cref="ArrangeLow"/> does something. Without it, a phone on its side shows the layout of a large window.</summary>
    public virtual bool HasLowLayout => false;

    /// <summary>Writes every text in the language of these phrases. Called when the screen is shown, and when the language changes.</summary>
    public abstract void Translate(Phrasebook phrases);

    /// <summary>Puts everything in its place. Called when the screen is shown, and when the window is turned.</summary>
    /// <param name="isUpright">Whether the window is taller than wide, as on a phone.</param>
    public virtual void Arrange(bool isUpright)
    {
    }

    /// <summary>Puts everything in its place in a window that is wide but low, as a phone on its side.</summary>
    public virtual void ArrangeLow()
    {
    }

    /// <summary>Frees the pictures of the maps and plans on this screen.</summary>
    public virtual void Dispose() => GC.SuppressFinalize(this);

    /// <param name="areKeysFree">Whether the screen may read the keyboard.</param>
    public virtual void Update(GameTime time, bool areKeysFree)
    {
    }
}
