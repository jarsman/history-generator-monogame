using Client;

using var game = new GameClient(new GameFiles(AppContext.BaseDirectory));
game.Run();
