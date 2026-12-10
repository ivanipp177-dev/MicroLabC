using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace MicroLab.App;

public partial class CalibrationWindow : Window
{
    private static readonly int[] Objectives = [4, 10, 20, 40, 100];
    private readonly BitmapSource? _currentImage;
    private readonly List<CalibrationRecord> _records;
    private readonly ObservableCollection<CalibrationTableRow> _rows = [];

    public CalibrationWindow(BitmapSource? currentImage, IEnumerable<CalibrationRecord> existingRecords,
        int selectedObjectiveMagnification)
    {
        InitializeComponent();
        _currentImage = currentImage;
        switch (selectedObjectiveMagnification)
        {
            case 10: Objective10Radio.IsChecked = true; break;
            case 20: Objective20Radio.IsChecked = true; break;
            case 40: Objective40Radio.IsChecked = true; break;
            case 100: Objective100Radio.IsChecked = true; break;
            default: Objective4Radio.IsChecked = true; break;
        }
        _records = existingRecords.ToList();
        CalibrationGrid.ItemsSource = _rows;
        if (_currentImage is null)
        {
            CurrentImageRadio.IsEnabled = false;
            FileSourceRadio.IsChecked = true;
        }
        RefreshRows();
    }

    public IReadOnlyList<CalibrationRecord> CalibrationRecords => _records;
    public int SelectedObjectiveMagnification => GetSelectedObjective();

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
            int selectedObjective = GetSelectedObjective();
            int[] magnifications = AllObjectivesRadio.IsChecked == true ? Objectives : [selectedObjective];

            foreach (int magnification in magnifications)
            {
                // При пересчёте на остальные объективы используем отношение их кратностей.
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

            RefreshRows();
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

    private int GetSelectedObjective() =>
        Objective10Radio.IsChecked == true ? 10 :
        Objective20Radio.IsChecked == true ? 20 :
        Objective40Radio.IsChecked == true ? 40 :
        Objective100Radio.IsChecked == true ? 100 : 4;

    private void RefreshRows()
    {
        _rows.Clear();
        foreach (int objective in Objectives)
        {
            var objectiveRecords = _records
                .Where(record => record.ObjectiveMagnification == objective)
                .OrderByDescending(record => record.CalibratedAt)
                .ToArray();
            if (objectiveRecords.Length == 0)
            {
                _rows.Add(new CalibrationTableRow($"{objective}×", "—", "—"));
                continue;
            }
            foreach (var record in objectiveRecords)
                _rows.Add(new CalibrationTableRow(
                    $"{objective}×",
                    $"{record.Width} × {record.Height}",
                    record.MicrometersPerPixel.ToString("0.######", CultureInfo.CurrentCulture)));
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}

public sealed record CalibrationTableRow(string Objective, string Resolution, string PixelSizeMicrometers);
