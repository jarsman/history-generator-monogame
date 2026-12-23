using Client.Screens;
using Client.Ui;
using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra;
using Myra.Graphics2D.UI;

namespace Client;

/// <summary>The window and the game loop. It shows one screen at a time.</summary>
public sealed class GameClient : Game
{
    /// <summary>The height in pixels that the sizes in the user interface are made for.</summary>
    private const int DesignHeight = 800;

    private readonly GameFiles _files;
    private readonly GraphicsDeviceManager _graphics;
    private readonly Dictionary<string, Phrasebook> _phrases;
    private Desktop? _desktop;
    private Screen? _screen;

    public GameClient(GameFiles files)
    {
        _files = files;
        _phrases = Phrasebook.Languages.ToDictionary(l => l, files.ReadPhrases);
        _graphics = new GraphicsDeviceManager(this)
        {
            GraphicsProfile = GraphicsProfile.HiDef, // a Large world needs a big texture
            PreferredBackBufferWidth = 1360,
            PreferredBackBufferHeight = DesignHeight,
        };
        Window.AllowUserResizing = true;
        Window.ClientSizeChanged += (_, _) => FitScale();
        IsMouseVisible = true;
        Language = Phrasebook.Languages[0];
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
        }
    }

    public Phrasebook Phrases => _phrases[Language];

    public Screen? Screen => _screen;

    public void Show(Screen screen)
    {
        _screen = screen;
        _desktop!.Root = screen.Root;
        screen.Translate(Phrases);
    }

    protected override void LoadContent()
    {
        MyraEnvironment.Game = this;
        Theme.Apply(_files.ReadFont());
        _desktop = new Desktop { TransformOrigin = Vector2.Zero, BoundsFetcher = ScreenArea };
        FitScale();
        Show(new WorldScreen(this, _files.ReadDefinitions()));
    }

    protected override void Update(GameTime gameTime)
    {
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

    /// <summary>The room for the user interface, in its own units: Myra enlarges it to the size of the window.</summary>
    private Rectangle ScreenArea()
    {
        Viewport window = GraphicsDevice.Viewport;
        Vector2 scale = _desktop?.Scale ?? Vector2.One;
        return new Rectangle(0, 0, (int)(window.Width / scale.X), (int)(window.Height / scale.Y));
    }

    /// <summary>Draws everything larger in a large window, in steps of a quarter.</summary>
    private void FitScale()
    {
        if (_desktop is not null)
        {
            float scale = Math.Max(1f, MathF.Floor(4f * Window.ClientBounds.Height / DesignHeight) / 4f);
            _desktop.Scale = new Vector2(scale);
        }
    }
}
