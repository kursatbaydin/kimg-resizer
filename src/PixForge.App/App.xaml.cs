using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Windows;
using ImageMagick;

namespace PixForge.App;

public partial class App : Application
{
    private const string PipeName = "KimgResizer_IPC_Pipe_v1";
    private const string MutexName = "Local\\KimgResizer_SingleInstance_v1";

    private Mutex? _singleInstanceMutex;
    private CancellationTokenSource? _pipeCts;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Automated smoke-test mode for published single-file EXE verification
        if (e.Args.Any(a => string.Equals(a, "--self-check", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                MagickNET.Initialize();
                using var probe = new MagickImage(MagickColors.White, 16, 16);
                using var ms = new MemoryStream();
                probe.Write(ms, MagickFormat.WebP);

                var testWindow = new MainWindow(isSelfCheck: true);
                SwitchLanguage("tr");
                SwitchLanguage("en");
                testWindow.Close();

                Shutdown(0);
                return;
            }
            catch (Exception ex)
            {
                try
                {
                    File.WriteAllText(
                        Path.Combine(Path.GetTempPath(), "kimg-self-check-error.txt"),
                        ex.ToString());
                }
                catch { }
                Shutdown(1);
                return;
            }
        }

        _singleInstanceMutex = new Mutex(true, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            ForwardArgsToRunningInstance(e.Args);
            Shutdown(0);
            return;
        }

        _mainWindow = new MainWindow();
        MainWindow = _mainWindow;
        _mainWindow.Show();

        if (e.Args.Length > 0)
        {
            _mainWindow.EnqueuePathsFromExternal(e.Args);
        }

        StartPipeServer();
    }

    private static void ForwardArgsToRunningInstance(string[] args)
    {
        if (args.Length == 0) return;

        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(1500);
            using var writer = new StreamWriter(client, Encoding.UTF8) { AutoFlush = true };
            foreach (var arg in args)
            {
                if (!string.IsNullOrWhiteSpace(arg))
                {
                    writer.WriteLine(arg);
                }
            }
        }
        catch
        {
            // Main instance busy or closing; fail silently
        }
    }

    private void StartPipeServer()
    {
        _pipeCts = new CancellationTokenSource();
        var token = _pipeCts.Token;

        Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.In,
                        NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(token);

                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var paths = new List<string>();
                    string? line;
                    while ((line = await reader.ReadLineAsync(token)) is not null)
                    {
                        if (!string.IsNullOrWhiteSpace(line))
                        {
                            paths.Add(line.Trim());
                        }
                    }

                    if (paths.Count > 0 && _mainWindow is not null)
                    {
                        Dispatcher.Invoke(() =>
                        {
                            if (_mainWindow.WindowState == WindowState.Minimized)
                            {
                                _mainWindow.WindowState = WindowState.Normal;
                            }
                            _mainWindow.Activate();
                            _mainWindow.EnqueuePathsFromExternal(paths);
                        });
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    await Task.Delay(150, token);
                }
            }
        }, token);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _pipeCts?.Cancel();
        _pipeCts?.Dispose();
        try { _singleInstanceMutex?.ReleaseMutex(); } catch { }
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    public void SwitchTheme(bool dark)
    {
        var merged = Resources.MergedDictionaries;
        if (merged.Count > 0)
        {
            merged[0] = new ResourceDictionary
            {
                Source = new Uri(dark ? "Themes/DarkTheme.xaml" : "Themes/LightTheme.xaml", UriKind.Relative)
            };
        }
    }

    public void SwitchLanguage(string langCode)
    {
        Localization.Loc.ApplyLanguage(langCode);
    }
}
