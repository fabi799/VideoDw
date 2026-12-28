using System.Reflection;
using System.Windows;
using VideoDw.Core.Services;

namespace VideoDw;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Headless CLI mode for automated QA and Windows Sandbox verification
        if (e.Args.Any(a => a.Equals("--extract-only", StringComparison.OrdinalIgnoreCase)))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                var extractor = new BinaryExtractor(Assembly.GetExecutingAssembly());
                var info = await extractor.EnsureExtractedAsync();
                Console.WriteLine($"VIDEODW_BIN={info.BinDirectory}");
                Console.WriteLine($"YTDLP={info.YtDlpPath}");
                Console.WriteLine($"FFMPEG={info.FfmpegPath}");
                Console.WriteLine($"FFPROBE={info.FfprobePath}");
                Console.WriteLine($"DENO={info.DenoPath}");
                Shutdown(0);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"VIDEODW_EXTRACT_ERROR={ex.Message}");
                Shutdown(1);
            }
            return;
        }

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }
}
