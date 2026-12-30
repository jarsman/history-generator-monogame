using App.Desktop;
using Client;

string saves = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HistoryGenerator");
using var game = new GameClient(new GameFiles(AppContext.BaseDirectory), new FolderSaves(saves), opensViewer: args.Contains("--viewer"), copier: Clipboard.CopyAsync, writer: TextFiles.Write);
game.Run();
