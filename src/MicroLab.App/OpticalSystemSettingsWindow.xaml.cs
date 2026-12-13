using System.Windows;
using System.Windows.Controls;

namespace MicroLab.App;

public partial class OpticalSystemSettingsWindow : Window
{
    private readonly MainViewModel _viewModel;

    public OpticalSystemSettingsWindow(MainViewModel viewModel, OpticalSystemSettingsDraft settings)
    {
        InitializeComponent();
        _viewModel = viewModel;
        Settings = settings;
        DataContext = Settings;
        UpdateCameraDetails();
    }

    public OpticalSystemSettingsDraft Settings { get; }

    private void Camera_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateCameraDetails();

    private void UpdateCameraDetails() =>
        CameraDetailsText.Text = _viewModel.GetOpticalCameraDetails(Settings.SelectedCamera);

    private void RefreshCameras_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.RefreshCamerasCommand.Execute(null);
        Settings.UpdateCameras(_viewModel.Cameras.ToArray(), _viewModel.SelectedCamera);
        UpdateCameraDetails();
    }

    private void AddObjective_Click(object sender, RoutedEventArgs e)
    {
        int magnification = 4;
        while (Settings.Objectives.Any(objective => objective.Magnification == magnification))
            magnification++;
        var objective = new ObjectiveProfile { Magnification = magnification };
        Settings.Objectives.Add(objective);
        ObjectivesGrid.SelectedItem = objective;
        ObjectivesGrid.ScrollIntoView(objective);
        ObjectivesGrid.BeginEdit();
    }

    private void RemoveObjective_Click(object sender, RoutedEventArgs e)
    {
        if (ObjectivesGrid.SelectedItem is ObjectiveProfile objective)
            Settings.Objectives.Remove(objective);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ObjectivesGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        ObjectivesGrid.CommitEdit(DataGridEditingUnit.Row, true);

        string? error = ValidateSettings();
        if (error is not null)
        {
            MessageBox.Show(this, error, "Проверьте оптическую систему",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
    }

    private string? ValidateSettings()
    {
        if (Settings.Objectives.Count == 0)
            return "Добавьте хотя бы один объектив.";
        if (Settings.Objectives.Any(objective => objective.Magnification <= 0 ||
            (objective.NumericalAperture is { } na && (!double.IsFinite(na) || na <= 0)) ||
            (objective.WorkingDistanceMm is { } wd && (!double.IsFinite(wd) || wd <= 0))))
            return "Увеличение должно быть положительным; NA и WD должны быть положительными или пустыми.";
        if (Settings.Objectives.Select(objective => objective.Magnification).Distinct().Count() != Settings.Objectives.Count)
            return "Увеличения объективов должны быть уникальны.";
        if (Settings.CMountMagnification is { } cMount &&
            (!double.IsFinite(cMount) || cMount < 0.30 || cMount > 2.50))
            return "Увеличение C-mount должно быть в диапазоне 0,30–2,50× или оставаться пустым.";
        return null;
    }
}
