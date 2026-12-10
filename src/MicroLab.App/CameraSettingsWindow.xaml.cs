using System.Windows;

namespace MicroLab.App;

public partial class CameraSettingsWindow : Window
{
    private readonly MainViewModel _viewModel;

    public CameraSettingsWindow(MainViewModel viewModel, CameraSettingsDraft settings)
    {
        InitializeComponent();
        _viewModel = viewModel;
        Settings = settings;
        DataContext = settings;
    }

    public CameraSettingsDraft Settings { get; }

    private void RefreshCameras_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.RefreshCamerasCommand.Execute(null);
        Settings.UpdateCameras(_viewModel.Cameras.ToArray(), _viewModel.SelectedCamera);
        UpdateCameraState();
    }

    private void OpenCamera_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.OpenCameraFromSettings(Settings.SelectedCamera, Settings.VideoResolution, Settings.PhotoResolution);
        UpdateCameraState();
    }

    private void CloseCamera_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.CloseCommand.Execute(null);
        UpdateCameraState();
    }

    private void UpdateCameraState() => Settings.UpdateCameraState(_viewModel.IsOpen, _viewModel.IsRecording);

    private void Save_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
