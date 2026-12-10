using System.Windows;

namespace MicroLab.App;

public partial class CameraSettingsWindow : Window
{
    public CameraSettingsWindow(CameraSettingsDraft settings)
    {
        InitializeComponent();
        Settings = settings;
        DataContext = settings;
    }

    public CameraSettingsDraft Settings { get; }

    private void Save_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
