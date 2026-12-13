using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using MicroLab.Core;

namespace MicroLab.App;

public partial class CalibrationWindow : Window
{
    private readonly BitmapSource? _currentImage;
    private readonly List<CalibrationRecord> _records;
    private readonly int[] _objectiveMagnifications;
    private readonly Resolution[] _supportedResolutions;
    private readonly Dictionary<DataGridColumn, Resolution> _resolutionColumns = [];
    private readonly ObservableCollection<CalibrationTableRow> _rows = [];
    private DataGridColumn? _selectedResolutionColumn;

    public CalibrationWindow(BitmapSource? currentImage, IEnumerable<CalibrationRecord> existingRecords,
        int selectedObjectiveMagnification, IEnumerable<ObjectiveProfile> objectives,
        IEnumerable<Resolution> supportedResolutions)
    {
        InitializeComponent();
        _currentImage = currentImage;
        _records = existingRecords.ToList();
        _objectiveMagnifications = objectives
            .Select(objective => objective.Magnification)
            .Where(magnification => magnification > 0)
            .Distinct()
            .Order()
            .ToArray();
        if (_objectiveMagnifications.Length == 0)
            _objectiveMagnifications = [selectedObjectiveMagnification > 0 ? selectedObjectiveMagnification : 4];
        _supportedResolutions = supportedResolutions
            .Where(resolution => resolution.Width > 0 && resolution.Height > 0)
            .GroupBy(resolution => (resolution.Width, resolution.Height))
            .Select(group => group.First())
            .OrderBy(resolution => (long)resolution.Width * resolution.Height)
            .ThenBy(resolution => resolution.Width)
            .ToArray();

        ObjectiveComboBox.ItemsSource = _objectiveMagnifications
            .Select(magnification => new ObjectiveProfile { Magnification = magnification })
            .ToArray();
        ObjectiveComboBox.SelectedValue = _objectiveMagnifications.Contains(selectedObjectiveMagnification)
            ? selectedObjectiveMagnification
            : _objectiveMagnifications[0];
        CalibrationGrid.ItemsSource = _rows;

        if (_currentImage is null)
        {
            CurrentImageRadio.IsEnabled = false;
            FileSourceRadio.IsChecked = true;
        }
        if (_supportedResolutions.Length == 0)
        {
            CalibrateButtonEnabled(false);
            CalibrationResultText.Text = "Сначала выберите камеру с доступными разрешениями.";
        }
        RefreshTable();
    }

    public IReadOnlyList<CalibrationRecord> CalibrationRecords => _records;
    public int SelectedObjectiveMagnification =>
        ObjectiveComboBox.SelectedValue is int value ? value : _objectiveMagnifications[0];

    private void BrowseImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выбрать изображение микрометра",
            Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|Все файлы|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };
        if (dialog.ShowDialog(this) == true)
        {
            ImagePathBox.Text = dialog.FileName;
            FileSourceRadio.IsChecked = true;
        }
    }

    private void Calibrate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            BitmapSource image = GetInputImage();
            var result = MicrometerCalibrationAnalyzer.Analyze(image);
            int selectedObjective = SelectedObjectiveMagnification;
            int[] magnifications = AllObjectivesRadio.IsChecked == true
                ? _objectiveMagnifications
                : [selectedObjective];

            foreach (int magnification in magnifications)
            {
                // Пока сохраняем существующее поведение оценки масштаба для остальных объективов.
                double scaleFactor = (double)selectedObjective / magnification;
                var record = new CalibrationRecord(
                    magnification,
                    image.PixelWidth,
                    image.PixelHeight,
                    result.MicrometersPerPixel * scaleFactor,
                    result.MinimumIntervals,
                    result.ScaleAngleDegrees,
                    DateTimeOffset.Now);
                int existingIndex = _records.FindIndex(item =>
                    item.ObjectiveMagnification == magnification &&
                    item.Width == image.PixelWidth && item.Height == image.PixelHeight);
                if (existingIndex >= 0) _records[existingIndex] = record;
                else _records.Add(record);
            }

            RefreshTable();
            CalibrationResultText.Text =
                $"Распознано отметок: {result.DetectedMarks}; крайние отметки разделены {result.MinimumIntervals} минимальными интервалами. " +
                $"Проекция между ними: {result.DistanceBetweenExtremeMarksPixels:0.0} px; шаг: {result.MarkPitchPixels:0.0} px; " +
                $"наклон шкалы к горизонтали: {result.ScaleAngleDegrees:+0.00;-0.00;0.00}°. " +
                $"Размер пикселя для {selectedObjective}×: {result.MicrometersPerPixel.ToString("0.######", CultureInfo.CurrentCulture)} мкм/px.";
            if (magnifications.Length > 1)
                CalibrationResultText.Text += " Значения для остальных объективов рассчитаны пропорционально кратности.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Не удалось выполнить калибровку",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private BitmapSource GetInputImage()
    {
        if (CurrentImageRadio.IsChecked == true && _currentImage is not null)
            return _currentImage;
        string path = ImagePathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new InvalidOperationException("Выберите файл изображения микрометра.");
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(Path.GetFullPath(path));
        image.EndInit();
        image.Freeze();
        return image;
    }

    private void RefreshTable()
    {
        _selectedResolutionColumn = null;
        _rows.Clear();
        CalibrationGrid.Columns.Clear();
        _resolutionColumns.Clear();
        CalibrationGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "Объектив",
            Binding = new System.Windows.Data.Binding(nameof(CalibrationTableRow.Objective)),
            Width = new DataGridLength(1.2, DataGridLengthUnitType.Star),
            IsReadOnly = true,
        });

        foreach (Resolution resolution in _supportedResolutions)
        {
            string lookupKey = ResolutionLookupKey(resolution.Width, resolution.Height);
            var column = new DataGridTextColumn
            {
                Header = $"{resolution.Width}х{resolution.Height}",
                Binding = new System.Windows.Data.Binding($"PixelSizes[{lookupKey}]")
                {
                    Mode = System.Windows.Data.BindingMode.OneWay,
                    TargetNullValue = "—",
                },
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                IsReadOnly = true,
            };
            CalibrationGrid.Columns.Add(column);
            _resolutionColumns[column] = resolution;
        }

        foreach (int magnification in _objectiveMagnifications)
        {
            var values = new Dictionary<string, string>();
            var objectiveRecords = _records
                .Where(item => item.ObjectiveMagnification == magnification && item.Width > 0 && item.Height > 0 &&
                    double.IsFinite(item.MicrometersPerPixel) && item.MicrometersPerPixel > 0)
                .ToArray();
            foreach (Resolution resolution in _supportedResolutions)
            {
                var record = objectiveRecords
                    .Where(item => item.Width == resolution.Width && item.Height == resolution.Height)
                    .OrderByDescending(item => item.CalibratedAt)
                    .FirstOrDefault();
                bool isApproximation = false;
                if (record is null)
                {
                    record = objectiveRecords
                        .OrderBy(item => Math.Abs(Math.Log((double)item.Width / resolution.Width)))
                        .ThenByDescending(item => item.CalibratedAt)
                        .FirstOrDefault();
                    isApproximation = record is not null;
                }

                string value = record is null
                    ? "—"
                    : (record.MicrometersPerPixel * record.Width / resolution.Width)
                        .ToString("0.######", CultureInfo.CurrentCulture);
                values[ResolutionLookupKey(resolution.Width, resolution.Height)] =
                    isApproximation ? $"≈ {value}" : value;
            }
            _rows.Add(new CalibrationTableRow(magnification, values));
        }
    }

    private static string ResolutionLookupKey(int width, int height) => $"{width}x{height}";

    private void DeleteRow_Click(object sender, RoutedEventArgs e) => DeleteSelectedRow();

    private void DeleteColumn_Click(object sender, RoutedEventArgs e) => DeleteSelectedColumn();

    private void CalibrationGrid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        DependencyObject? source = e.OriginalSource as DependencyObject;
        while (source is not null && source is not DataGridColumnHeader)
            source = VisualTreeHelper.GetParent(source);
        if (source is not DataGridColumnHeader header || !_resolutionColumns.ContainsKey(header.Column))
        {
            if (_selectedResolutionColumn is not null)
            {
                var previousHeader = FindColumnHeader(_selectedResolutionColumn);
                if (previousHeader is not null) previousHeader.ClearValue(Control.BackgroundProperty);
            }
            _selectedResolutionColumn = null;
            return;
        }

        if (_selectedResolutionColumn is not null)
        {
            var previousHeader = FindColumnHeader(_selectedResolutionColumn);
            if (previousHeader is not null) previousHeader.ClearValue(Control.BackgroundProperty);
        }
        _selectedResolutionColumn = header.Column;
        header.Background = new SolidColorBrush(Color.FromRgb(220, 235, 250));
        CalibrationGrid.Focus();
        e.Handled = true;
    }

    private DataGridColumnHeader? FindColumnHeader(DataGridColumn column)
    {
        foreach (var header in FindVisualChildren<DataGridColumnHeader>(CalibrationGrid))
            if (ReferenceEquals(header.Column, column)) return header;
        return null;
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (T descendant in FindVisualChildren<T>(child)) yield return descendant;
        }
    }

    private void CalibrationGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete) return;
        if (_selectedResolutionColumn is not null)
            DeleteSelectedColumn();
        else if (Keyboard.FocusedElement is DataGridCell cell && _resolutionColumns.ContainsKey(cell.Column))
            DeleteSelectedColumn();
        else if (Keyboard.FocusedElement is DataGridRowHeader || CalibrationGrid.SelectedItem is CalibrationTableRow)
            DeleteSelectedRow();
        else if (CalibrationGrid.CurrentCell.Column is { } currentColumn && _resolutionColumns.ContainsKey(currentColumn))
            DeleteSelectedColumn();
        else
            return;
        e.Handled = true;
    }

    private void DeleteSelectedRow()
    {
        if (CalibrationGrid.SelectedItem is not CalibrationTableRow row) return;
        if (MessageBox.Show(this, $"Удалить калибровки для объектива {row.Magnification}×?",
            "Удаление строки", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        _records.RemoveAll(record => record.ObjectiveMagnification == row.Magnification);
        CalibrationResultText.Text = $"Удалены калибровки объектива {row.Magnification}×.";
        RefreshTable();
    }

    private void DeleteSelectedColumn()
    {
        DataGridColumn? column = _selectedResolutionColumn ?? CalibrationGrid.CurrentCell.Column;
        if (column is null || !_resolutionColumns.TryGetValue(column, out Resolution resolution))
        {
            column = CalibrationGrid.SelectedCells
                .Select(cell => cell.Column)
                .LastOrDefault(candidate => _resolutionColumns.ContainsKey(candidate));
            if (column is null || !_resolutionColumns.TryGetValue(column, out resolution)) return;
        }

        if (MessageBox.Show(this,
            $"Удалить калибровки для разрешения {resolution.Width} × {resolution.Height} во всех строках?",
            "Удаление столбца", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        _records.RemoveAll(record => record.Width == resolution.Width && record.Height == resolution.Height);
        CalibrationResultText.Text = $"Удалены калибровки для {resolution.Width} × {resolution.Height}.";
        RefreshTable();
    }

    private void CalibrateButtonEnabled(bool enabled) => CalibrateButton.IsEnabled = enabled;

    private void Save_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}

public sealed class CalibrationTableRow(int magnification, Dictionary<string, string> pixelSizes)
{
    public int Magnification { get; } = magnification;
    public string Objective => $"{Magnification}×";
    public Dictionary<string, string> PixelSizes { get; } = pixelSizes;
}
