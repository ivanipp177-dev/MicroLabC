using System.Windows;
using MicroLab.Camera.Simulated;
using MicroLab.Camera.ToupTek;
using MicroLab.Capture;
using MicroLab.Core;
using MicroLab.Recording;
using Microsoft.Extensions.DependencyInjection;

namespace MicroLab.App;

public partial class App : Application
{
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool sim = e.Args.Any(a => a.Equals("--sim", StringComparison.OrdinalIgnoreCase));

        var services = new ServiceCollection();
        // Подключение модулей. Новый функционал = новая библиотека + строка здесь.
        services.AddModule<ToupTekCameraModule>();
        if (sim) services.AddModule<SimulatedCameraModule>();
        services.AddModule<RecordingModule>();
        services.AddModule<CaptureModule>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        _services = services.BuildServiceProvider();

        DispatcherUnhandledException += (_, ex) =>
        {
            MessageBox.Show(ex.Exception.Message, "MicroLab — ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
