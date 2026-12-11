using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using MicroLab.Wpf;
using Microsoft.Win32;

namespace MicroLab.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = _vm = vm;
        PreviewMouseDown += OnWindowPreviewMouseDown;
        PreviewKeyDown += OnWindowPreviewKeyDown;
        Closing += (_, _) => _vm.Dispose();
    }

    private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!IsInsideImageViewer(e.OriginalSource as DependencyObject))
            _vm.DeselectSelectedMeasurement();
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete || Keyboard.FocusedElement is TextBoxBase || Keyboard.FocusedElement is PasswordBox) return;
        if (_vm.DeleteSelectedMeasurement()) e.Handled = true;
    }

    private static bool IsInsideImageViewer(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ZoomImageView || source is CameraView) return true;
            if (source is Visual || source is Visual3D)
                source = VisualTreeHelper.GetParent(source);
            else if (source is FrameworkContentElement frameworkContent)
                source = frameworkContent.Parent;
            else if (source is ContentElement content)
                source = ContentOperations.GetParent(content);
            else
                source = LogicalTreeHelper.GetParent(source);
        }
        return false;
    }

    private void BrowseFolder_Click(object sender, RoutedEventArgs e) => ChooseOutputFolder();

    private void SettingsFolders_Click(object sender, RoutedEventArgs e) => ChooseOutputFolder();

    private void ChooseOutputFolder()
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Папка для видеозаписей",
            InitialDirectory = _vm.OutputDirectory,
        };
        if (dlg.ShowDialog(this) == true) _vm.SetOutputDirectory(dlg.FolderName);
    }

    private void CameraSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new CameraSettingsWindow(_vm, _vm.CreateCameraSettingsDraft()) { Owner = this };
        if (dialog.ShowDialog() == true)
            RunFileAction(() => _vm.ApplyCameraSettings(dialog.Settings));
    }

    private void FilesSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FilesSettingsWindow(_vm.CreateFilesSettingsDraft()) { Owner = this };
        if (dialog.ShowDialog() == true)
            RunFileAction(() => _vm.ApplyFilesSettings(dialog.Settings));
    }

    private void MeasurementSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new MeasurementSettingsWindow(_vm.CreateMeasurementSettingsDraft()) { Owner = this };
        if (dialog.ShowDialog() == true)
            RunFileAction(() => _vm.ApplyMeasurementSettings(dialog.Settings));
    }

    private void OpenImage_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            InitialDirectory = ExistingDirectory(_vm.WorkingDirectory),
            Title = "Открыть изображение",
            Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|Все файлы|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };
        if (dlg.ShowDialog(this) != true) return;
        RunFileAction(() => _vm.OpenImage(dlg.FileName));
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.HasMeasurementOverlay)
        {
            SaveAs_Click(sender, e);
            return;
        }
        RunFileAction(() => _vm.SaveSelected());
    }

    private void SaveAs_Click(object sender, RoutedEventArgs e)
    {
        string fileName = _vm.SelectedWorkspaceTab is SnapshotTab snapshot
            ? Path.GetFileNameWithoutExtension(snapshot.Path)
            : $"{_vm.SnapshotPrefix}_{DateTime.Now:yyyyMMdd_HHmmss_fff}";
        var dlg = new SaveFileDialog
        {
            InitialDirectory = ExistingDirectory(_vm.WorkingDirectory),
            Title = "Сохранить изображение как",
            Filter = "PNG (*.png)|*.png|JPEG (*.jpg)|*.jpg|BMP (*.bmp)|*.bmp|TIFF (*.tiff)|*.tiff",
            FilterIndex = _vm.SnapshotFormatFilterIndex,
            DefaultExt = _vm.SnapshotExtension,
            AddExtension = false,
            FileName = fileName,
            OverwritePrompt = true,
        };
        if (dlg.ShowDialog(this) != true) return;
        string extension = dlg.FilterIndex switch
        {
            2 => ".jpg",
            3 => ".bmp",
            4 => ".tiff",
            _ => ".png",
        };
        string targetPath = Path.ChangeExtension(dlg.FileName, extension);
        RunFileAction(() => _vm.SaveSelected(targetPath));
    }

    private static string ExistingDirectory(string path) =>
        Directory.Exists(path) ? path : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void Calibration_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new CalibrationWindow(_vm.GetCalibrationImage(), _vm.GetCalibrationRecords(),
            _vm.CurrentObjectiveMagnification) { Owner = this };
        if (dialog.ShowDialog() == true)
            RunFileAction(() =>
            {
                _vm.SaveCalibrationRecords(dialog.CalibrationRecords);
                _vm.CurrentObjectiveMagnification = dialog.SelectedObjectiveMagnification;
            });
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        string version = typeof(MainWindow).Assembly.GetName().Version?.ToString() ?? "не указана";
        MessageBox.Show(this,
            $"MicroLab — захват видео с микроскопической камеры.\nВерсия: {version}",
            "О программе", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void RunFileAction(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Ошибка работы с файлом", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

public sealed class InvertBool : IValueConverter
{
    public static readonly InvertBool Instance = new();
    public object Convert(object value, Type t, object p, CultureInfo c) => value is not true;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => value is not true;
}

public sealed class NotNullToVisibility : IValueConverter
{
    public static readonly NotNullToVisibility Instance = new();
    public object Convert(object? value, Type t, object p, CultureInfo c) =>
        string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}
