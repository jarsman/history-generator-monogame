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

    /// <summary>The same for a window that is taller than wide, as on a phone.</summary>
    private static readonly Point UprightDesign = new(360, 760);

    private const string LanguageSave = "language";

    private readonly GameFiles _files;
    private readonly bool _opensViewer;
    private readonly GraphicsDeviceManager _graphics;
    private readonly Dictionary<string, Phrasebook> _phrases;
    private Desktop? _desktop;
    private Screen? _screen;
    private Point _windowSize;
    private Point? _finger;
    private Point _mouse;

    /// <param name="opensViewer">Whether the first screen is the world viewer, and not the idle game.</param>
    public GameClient(GameFiles files, ISaves saves, bool opensViewer = false)
    {
        _opensViewer = opensViewer;
        _files = files;
        Saves = saves;
        _phrases = Phrasebook.Languages.ToDictionary(l => l, files.ReadPhrases);
        _graphics = new GraphicsDeviceManager(this)
        {
            GraphicsProfile = GraphicsProfile.HiDef, // a Large world needs a big texture
            PreferredBackBufferWidth = Design.X,
            PreferredBackBufferHeight = Design.Y,
        };
        Window.AllowUserResizing = true;
        IsMouseVisible = true;
        Language = saves.Read(LanguageSave) is { } last && Phrasebook.Languages.Contains(last) ? last : Phrasebook.Languages[0];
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

    /// <summary>The definition files by name. Ready when the first screen is made.</summary>
    public IReadOnlyDictionary<string, string> Definitions { get; private set; } = new Dictionary<string, string>();

    private bool IsUpright => _windowSize.Y > _windowSize.X;

    public void Show(Screen screen)
    {
        _screen = screen;
        _desktop!.Root = screen.Root;
        screen.Arrange(IsUpright);
        screen.Translate(Phrases);
    }

    protected override void LoadContent()
    {
        MyraEnvironment.Game = this;
        MyraEnvironment.MouseInfoGetter = ReadPointer;
        Theme.Apply(_files.ReadFont());
        _desktop = new Desktop { TransformOrigin = Vector2.Zero, BoundsFetcher = ScreenArea };
        FitWindow();
        Definitions = _files.ReadDefinitions();
        Show(_opensViewer ? new WorldScreen(this, Definitions) : new FateStartScreen(this));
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
        GraphicsDevice.Clear(Theme.Night);
        _desktop?.Render();
        base.Draw(gameTime);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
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
        bool wasUpright = IsUpright;
        _windowSize = size;
        // On a phone the width counts most, so it is filled exactly. Other windows go in steps of a quarter.
        float scale = IsUpright
            ? Math.Min(size.X / (float)UprightDesign.X, size.Y / (float)UprightDesign.Y)
            : MathF.Floor(4f * size.Y / Design.Y) / 4f;
        _desktop!.Scale = new Vector2(Math.Max(1f, scale));
        if (IsUpright != wasUpright)
        {
            _screen?.Arrange(IsUpright);
        }
    }
}
