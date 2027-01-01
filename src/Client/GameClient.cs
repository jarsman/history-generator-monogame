using Client.Screens;
using Client.Ui;
using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input.Touch;
using Myra;
using Myra.Graphics2D.UI;

namespace Client;

/// <summary>The window and the game loop. It shows one screen at a time.</summary>
public sealed class GameClient : Microsoft.Xna.Framework.Game
{
    /// <summary>The size in pixels that the user interface is made for.</summary>
    private static readonly Point Design = new(1360, 800);

    /// <summary>The narrowest upright window, as on a phone. Its height is up to the screen.</summary>
    private const int UprightWidth = 360;

    /// <summary>The size for a phone on its side.</summary>
    private static readonly Point LowDesign = new(640, 360);

    /// <summary>Below this height, in pixels of a screen that is not dense, a wide window is that of a phone on its side.</summary>
    private const int LowHeight = 520;

    private const string LanguageSave = "language";

    /// <summary>The looks of the viewer that stands alone and of the idle game: files of assets/themes.</summary>
    private const string ViewerLook = "manuscript";
    private const string GameLook = "night";

    private readonly GameFiles _files;
    private readonly Func<float> _pixelDensity;
    private readonly GraphicsDeviceManager _graphics;
    private readonly Dictionary<string, Phrasebook> _phrases;
    private Desktop? _desktop;
    private Screen? _screen;
    private Point _windowSize;
    private WindowShape _shape;
    private Point? _finger;
    private Point _mouse;

    /// <param name="opensViewer">Whether the first screen is the world viewer, and not the idle game.</param>
    /// <param name="pixelDensity">How many pixels of the screen stand for one, as phones have small ones. 1 if it is not given.</param>
    /// <param name="language">One of Phrasebook.Languages, for a player who never picked one.</param>
    /// <param name="copier">Puts a text on the clipboard, and says whether it did.</param>
    /// <param name="writer">Writes a text to a new file where its owner finds it, and says where that is, or null if it could not.</param>
    public GameClient(GameFiles files, ISaves saves, bool opensViewer = false, Func<float>? pixelDensity = null, string? language = null,
        Func<string, Task<bool>>? copier = null, Func<string, string, string?>? writer = null)
    {
        OpensViewer = opensViewer;
        _pixelDensity = pixelDensity ?? (() => 1f);
        _files = files;
        Saves = saves;
        Copier = copier;
        Writer = writer;
        _phrases = Phrasebook.Languages.ToDictionary(l => l, files.ReadPhrases);
        _graphics = new GraphicsDeviceManager(this)
        {
            GraphicsProfile = GraphicsProfile.HiDef, // the map of a Large world has very many corners
            PreferredBackBufferWidth = Design.X,
            PreferredBackBufferHeight = Design.Y,
        };
        Window.AllowUserResizing = true;
        IsMouseVisible = true;
        Language = saves.Read(LanguageSave) is { } last && Phrasebook.Languages.Contains(last) ? last : language ?? Phrasebook.Languages[0];
    }

    /// <summary>One of Phrasebook.Languages. Every text on the screen follows it.</summary>
    public string Language
    {
        get;
        set
        {
            field = value;
            Window.Title = Phrases["ui.title"];
            _screen?.Translate(Phrases);
            if (_screen is not null)
            {
                Saves.Write(LanguageSave, value); // the player picked it
            }
        }
    }

    public Phrasebook Phrases => _phrases[Language];

    public Screen? Screen => _screen;

    public ISaves Saves { get; }

    /// <summary>Puts a text on the clipboard, and says whether it did. Null where that cannot be done.</summary>
    public Func<string, Task<bool>>? Copier { get; }

    /// <summary>Writes a text to a file with a name like this one, and says where it is. Null where that cannot be done.</summary>
    public Func<string, string, string?>? Writer { get; }

    /// <summary>Whether the world viewer stands alone, and does not belong to the idle game.</summary>
    public bool OpensViewer { get; }

    /// <summary>The definition files by name. Ready when the first screen is made.</summary>
    public IReadOnlyDictionary<string, string> Definitions { get; private set; } = new Dictionary<string, string>();

    private enum WindowShape
    {
        Wide,
        Upright,
        Low,
    }

    /// <param name="keepsLast">Whether the last screen will be shown again. Otherwise it is over.</param>
    public void Show(Screen screen, bool keepsLast = false)
    {
        if (!keepsLast)
        {
            _screen?.Dispose();
        }
        _screen = screen;
        _desktop!.Root = screen.Root;
        _shape = Fit(screen);
        Arrange(screen);
        screen.Translate(Phrases);
    }

    protected override void LoadContent()
    {
        MyraEnvironment.Game = this;
        MyraEnvironment.MouseInfoGetter = ReadPointer;
        Theme.Apply(_files.ReadLook(OpensViewer ? ViewerLook : GameLook), GraphicsDevice, _files.ReadFont);
        _desktop = new Desktop { TransformOrigin = Vector2.Zero, BoundsFetcher = ScreenArea };
        FitWindow();
        Definitions = _files.ReadDefinitions();
        Show(OpensViewer ? new WorldScreen(this, Definitions) : new FateStartScreen(this));
    }

    protected override void Update(GameTime gameTime)
    {
        FitWindow();
        // While the player writes in a text box, the keys belong to it.
        _screen?.Update(gameTime, areKeysFree: IsActive && _desktop?.FocusedKeyboardWidget is not TextBox);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        _screen?.DrawAside();
        GraphicsDevice.Clear(Theme.Ground);
        _desktop?.Render();
        base.Draw(gameTime);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _screen?.Dispose();
            _desktop?.Dispose();
            _graphics.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>The mouse, or the first finger in place of it, as Myra knows only a mouse.</summary>
    private MouseInfo ReadPointer()
    {
        MouseInfo mouse = MyraEnvironment.DefaultMouseInfoGetter();
        TouchCollection touches = TouchPanel.GetState();
        TouchLocation first = touches.FirstOrDefault(t => t.State is TouchLocationState.Pressed or TouchLocationState.Moved);
        if (first.State != TouchLocationState.Invalid)
        {
            _finger = first.Position.ToPoint();
            mouse.IsLeftButtonDown = true;
        }
        else if (mouse.IsLeftButtonDown || mouse.Position != _mouse)
        {
            _finger = null; // the mouse is in use again
        }
        _mouse = mouse.Position;
        mouse.Position = _finger ?? mouse.Position;
        return mouse;
    }

    /// <summary>The room for the user interface, in its own units: Myra enlarges it to the size of the window.</summary>
    private Rectangle ScreenArea()
    {
        Vector2 scale = _desktop?.Scale ?? Vector2.One;
        return new Rectangle(0, 0, (int)(_windowSize.X / scale.X), (int)(_windowSize.Y / scale.Y));
    }

    /// <summary>Follows the size of the window. In a large one, everything is drawn larger.</summary>
    private void FitWindow()
    {
        Point size = GraphicsDevice.Viewport.Bounds.Size;
        if (size == _windowSize)
        {
            return;
        }
        _windowSize = size;
        if (_screen is not null)
        {
            WindowShape last = _shape;
            _shape = Fit(_screen);
            if (_shape != last)
            {
                Arrange(_screen);
            }
        }
    }

    /// <summary>Finds the shape of the window for a screen, and enlarges everything to fill it.</summary>
    private WindowShape Fit(Screen screen)
    {
        Point size = _windowSize;
        WindowShape shape = size.Y > size.X ? WindowShape.Upright
            : screen.HasLowLayout && size.Y < LowHeight * _pixelDensity() ? WindowShape.Low
            : WindowShape.Wide;
        // On a phone the narrow side counts most, so it is filled exactly. Other windows go in steps of a quarter.
        float scale = shape switch
        {
            WindowShape.Upright => Math.Min(size.X / (float)UprightWidth, size.Y / (float)screen.UprightHeight),
            WindowShape.Low => Math.Min(size.X / (float)LowDesign.X, size.Y / (float)LowDesign.Y),
            _ => MathF.Floor(4f * size.Y / Design.Y) / 4f,
        };
        _desktop!.Scale = new Vector2(Math.Max(1f, scale));
        return shape;
    }

    private void Arrange(Screen screen)
    {
        if (_shape == WindowShape.Low)
        {
            screen.ArrangeLow();
        }
        else
        {
            screen.Arrange(_shape == WindowShape.Upright);
        }
    }
}
