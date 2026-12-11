using System.Globalization;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MicroLab.App;

public sealed record MeasurementColorOption(string Name, Color Color, string Hex)
{
    public Brush Brush => new SolidColorBrush(Color);
    public override string ToString() => Name;
}

public sealed record MeasurementResultFormatOption(MeasurementResultFormat Format, string Name)
{
    public override string ToString() => Name;
}

public sealed partial class MeasurementSettingsDraft : ObservableObject
{
    public static IReadOnlyList<int> SignificantDigitOptions { get; } = [2, 3, 4];

    public static IReadOnlyList<MeasurementColorOption> LineColors { get; } =
    [
        new("Чёрный", Color.FromRgb(0, 0, 0), "#FF000000"),
        new("Серебристый", Color.FromRgb(192, 192, 192), "#FFC0C0C0"),
        new("Серый", Color.FromRgb(128, 128, 128), "#FF808080"),
        new("Белый", Color.FromRgb(255, 255, 255), "#FFFFFFFF"),
        new("Тёмно-красный", Color.FromRgb(128, 0, 0), "#FF800000"),
        new("Красный", Color.FromRgb(255, 0, 0), "#FFFF0000"),
        new("Фиолетовый", Color.FromRgb(128, 0, 128), "#FF800080"),
        new("Фуксия", Color.FromRgb(255, 0, 255), "#FFFF00FF"),
        new("Тёмно-зелёный", Color.FromRgb(0, 128, 0), "#FF008000"),
        new("Лайм", Color.FromRgb(0, 255, 0), "#FF00FF00"),
        new("Оливковый", Color.FromRgb(128, 128, 0), "#FF808000"),
        new("Жёлтый", Color.FromRgb(255, 255, 0), "#FFFFFF00"),
        new("Тёмно-синий", Color.FromRgb(0, 0, 128), "#FF000080"),
        new("Синий", Color.FromRgb(0, 0, 255), "#FF0000FF"),
        new("Бирюзовый", Color.FromRgb(0, 128, 128), "#FF008080"),
        new("Голубой", Color.FromRgb(0, 255, 255), "#FF00FFFF"),
    ];

    public static IReadOnlyList<MeasurementResultFormatOption> ResultFormats { get; } =
    [
        new(MeasurementResultFormat.Markdown, "Markdown (*.md)"),
        new(MeasurementResultFormat.Text, "Текст (*.txt)"),
        new(MeasurementResultFormat.Csv, "CSV (*.csv)"),
        new(MeasurementResultFormat.Excel, "Excel (*.xlsx)"),
    ];

    public MeasurementSettingsDraft(int significantDigits, string lineColorHex,
        double scaleBarLengthMicrometers, MeasurementResultFormat resultFormat)
    {
        _significantDigits = SignificantDigitOptions.Contains(significantDigits) ? significantDigits : 2;
        _selectedLineColor = LineColors.FirstOrDefault(option =>
            string.Equals(option.Hex, lineColorHex, StringComparison.OrdinalIgnoreCase)) ?? LineColors[11];
        _scaleLengthText = scaleBarLengthMicrometers.ToString("G", CultureInfo.CurrentCulture);
        _resultFormat = Enum.IsDefined(resultFormat) ? resultFormat : MeasurementResultFormat.Markdown;
    }

    public IReadOnlyList<MeasurementColorOption> Colors => LineColors;
    public IReadOnlyList<MeasurementResultFormatOption> Formats => ResultFormats;

    [ObservableProperty] private int _significantDigits;
    [ObservableProperty] private MeasurementColorOption _selectedLineColor;
    [ObservableProperty] private string _scaleLengthText;
    [ObservableProperty] private MeasurementResultFormat _resultFormat;

    public bool TryGetScaleLength(out double length)
    {
        if (!double.TryParse(ScaleLengthText, NumberStyles.Float, CultureInfo.CurrentCulture, out length) ||
            !double.IsFinite(length) || length < 0.01 || length > 1_000_000)
        {
            length = 0;
            return false;
        }
        return true;
    }
}
