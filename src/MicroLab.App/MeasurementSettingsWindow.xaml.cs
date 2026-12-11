using System.Windows;

namespace MicroLab.App;

public partial class MeasurementSettingsWindow : Window
{
    public MeasurementSettingsWindow(MeasurementSettingsDraft settings)
    {
        InitializeComponent();
        Settings = settings;
        DataContext = settings;
    }

    public MeasurementSettingsDraft Settings { get; }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (Settings.SignificantDigits is < 2 or > 4)
        {
            MessageBox.Show(this, "Выберите от 2 до 4 значащих цифр.", Title,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!Settings.TryGetScaleLength(out _))
        {
            MessageBox.Show(this, "Укажите длину шкалы от 0,01 до 1 000 000 мкм.", Title,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (Settings.SelectedLineColor is null || !Enum.IsDefined(Settings.ResultFormat))
        {
            MessageBox.Show(this, "Выберите цвет линий и формат результата.", Title,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
    }
}
