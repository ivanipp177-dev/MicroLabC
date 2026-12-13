using System.IO;
using System.Text.Json;
using MicroLab.Core;

namespace MicroLab.App;

public enum ImageFileFormat
{
    Png,
    Jpeg,
    Bmp,
    Tiff,
}

public enum MeasurementResultFormat
{
    Markdown,
    Text,
    Csv,
    Excel,
}

internal sealed class AppPreferences
{
    public AppPreferences() { }

    public string SessionDirectory { get; set; } = DefaultSessionDirectory;
    public string WorkingDirectory { get; set; } = DefaultWorkingDirectory;
    public string SnapshotPrefix { get; set; } = "snap";
    public ImageFileFormat SnapshotFormat { get; set; } = ImageFileFormat.Png;
    public int CurrentObjectiveMagnification { get; set; } = 4;
    public List<ObjectiveProfile> Objectives { get; set; } = ObjectiveProfile.CreateDefaults();
    public double? CMountMagnification { get; set; }
    public int MeasurementSignificantDigits { get; set; } = 2;
    public string MeasurementLineColorHex { get; set; } = "#FFFFFF00";
    public double ScaleBarLengthMicrometers { get; set; } = 10;
    public MeasurementResultFormat MeasurementResultFileFormat { get; set; } = MeasurementResultFormat.Markdown;
    public string? CameraProvider { get; set; }
    public string? CameraId { get; set; }
    public bool AutoExposureOnStartup { get; set; } = true;
    public Resolution? VideoResolution { get; set; }
    public Resolution? PhotoResolution { get; set; }
    public List<CalibrationRecord> Calibrations { get; set; } = [];

    private static string DefaultWorkingDirectory =>
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) is { Length: > 0 } path
            ? path
            : AppContext.BaseDirectory;

    private static string DefaultSessionDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) is { Length: > 0 } pictures
            ? pictures
            : DefaultWorkingDirectory,
        "MicroLab", "Sessions");

    private static string PreferencesPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MicroLab", "settings.json");

    public static AppPreferences Load()
    {
        try
        {
            if (!File.Exists(PreferencesPath)) return new AppPreferences();
            var preferences = JsonSerializer.Deserialize<AppPreferences>(File.ReadAllText(PreferencesPath))
                ?? new AppPreferences();
            if (string.IsNullOrWhiteSpace(preferences.SessionDirectory))
                preferences.SessionDirectory = DefaultSessionDirectory;
            if (string.IsNullOrWhiteSpace(preferences.WorkingDirectory))
                preferences.WorkingDirectory = DefaultWorkingDirectory;
            if (string.IsNullOrWhiteSpace(preferences.SnapshotPrefix) ||
                preferences.SnapshotPrefix.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                preferences.SnapshotPrefix = "snap";
            if (!Enum.IsDefined(preferences.SnapshotFormat))
                preferences.SnapshotFormat = ImageFileFormat.Png;
            preferences.Objectives ??= ObjectiveProfile.CreateDefaults();
            preferences.Objectives = preferences.Objectives
                .Where(objective => objective is not null && objective.Magnification > 0 &&
                    (!objective.NumericalAperture.HasValue ||
                     (double.IsFinite(objective.NumericalAperture.Value) && objective.NumericalAperture.Value > 0)) &&
                    (!objective.WorkingDistanceMm.HasValue ||
                     (double.IsFinite(objective.WorkingDistanceMm.Value) && objective.WorkingDistanceMm.Value > 0)))
                .GroupBy(objective => objective.Magnification)
                .Select(group => group.First())
                .OrderBy(objective => objective.Magnification)
                .ToList();
            if (preferences.Objectives.Count == 0)
                preferences.Objectives = ObjectiveProfile.CreateDefaults();
            if (preferences.Objectives.All(objective => objective.Magnification != preferences.CurrentObjectiveMagnification))
                preferences.CurrentObjectiveMagnification = preferences.Objectives[0].Magnification;
            if (preferences.CMountMagnification is { } cMount &&
                (!double.IsFinite(cMount) || cMount < 0.30 || cMount > 2.50))
                preferences.CMountMagnification = null;
            if (preferences.MeasurementSignificantDigits is < 2 or > 4)
                preferences.MeasurementSignificantDigits = 2;
            if (!MeasurementSettingsDraft.LineColors.Any(option =>
                string.Equals(option.Hex, preferences.MeasurementLineColorHex, StringComparison.OrdinalIgnoreCase)))
                preferences.MeasurementLineColorHex = "#FFFFFF00";
            if (!double.IsFinite(preferences.ScaleBarLengthMicrometers) ||
                preferences.ScaleBarLengthMicrometers < 0.01 || preferences.ScaleBarLengthMicrometers > 1_000_000)
                preferences.ScaleBarLengthMicrometers = 10;
            if (!Enum.IsDefined(preferences.MeasurementResultFileFormat))
                preferences.MeasurementResultFileFormat = MeasurementResultFormat.Markdown;
            preferences.Calibrations ??= [];
            return preferences;
        }
        catch
        {
            return new AppPreferences();
        }
    }

    public void Save()
    {
        string directory = Path.GetDirectoryName(PreferencesPath)!;
        Directory.CreateDirectory(directory);
        string temporaryPath = PreferencesPath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporaryPath, PreferencesPath, overwrite: true);
    }
}
