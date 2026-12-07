using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MicroLab.Camera.Simulated;
using MicroLab.Camera.ToupTek;
using MicroLab.Capture;
using MicroLab.Core;
using MicroLab.Wpf;

namespace Camera.TestApp;

/// <summary>Минимальное тестовое приложение модуля камеры: список, разрешение, предпросмотр.</summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool sim = e.Args.Contains("--sim");
        ICameraProvider[] providers = sim
            ? [new ToupTekCameraProvider(), new SimulatedCameraProvider()]
            : [new ToupTekCameraProvider()];
        var session = new CaptureSession(providers, new CaptureSettings());
        var presenter = new FramePresenter(Dispatcher);

        var cameras = new ComboBox { Width = 260, Margin = new Thickness(4) };
        var resolutions = new ComboBox { Width = 140, Margin = new Thickness(4) };
        var open = new Button { Content = "Открыть", Margin = new Thickness(4), Padding = new Thickness(8, 2, 8, 2) };
        var info = new TextBlock { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(cameras); top.Children.Add(open); top.Children.Add(resolutions); top.Children.Add(info);
        var view = new CameraView { Presenter = presenter };
        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top); root.Children.Add(view);

        try { foreach (var c in session.FindCameras()) cameras.Items.Add(c); }
        catch (Exception ex) { info.Text = ex.Message; }
        cameras.SelectedIndex = cameras.Items.Count > 0 ? 0 : -1;
        if (cameras.Items.Count == 0) info.Text = "Камеры не найдены (запустите с --sim для эмулятора)";

        bool syncing = false;
        open.Click += (_, _) =>
        {
            if (cameras.SelectedItem is not CameraInfo ci) return;
            try
            {
                presenter.Attach(session.Open(ci));
                syncing = true;
                resolutions.ItemsSource = session.Resolutions;
                resolutions.SelectedItem = session.Camera!.CurrentResolution;
                syncing = false;
                if (!session.MinResolutionSupported) info.Text = "Нет 1920x1080 — показаны все разрешения";
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        };
        resolutions.SelectionChanged += (_, _) =>
        {
            if (!syncing && resolutions.SelectedItem is Resolution r) session.ChangeResolution(r);
        };
        session.CameraFaulted += (_, f) => Dispatcher.BeginInvoke(() => info.Text = "Сбой: " + f.Message);

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        timer.Tick += (_, _) =>
        {
            if (session.Camera is { } cam) info.Text = $"{cam.CurrentResolution}  {cam.MeasuredFps:0.0} к/с  кадров {cam.TotalFrames}";
        };
        timer.Start();

        var w = new Window { Title = "Camera.TestApp — модуль камеры", Width = 1100, Height = 750, Content = root };
        w.Closed += (_, _) => { timer.Stop(); presenter.Dispose(); session.Dispose(); };
        MainWindow = w;
        w.Show();
    }
}
