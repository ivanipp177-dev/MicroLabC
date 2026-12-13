using System.IO;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MicroLab.Capture;
using MicroLab.Core;
using MicroLab.Imaging;
using MicroLab.Recording;
using MicroLab.Wpf;

using MicroLab.Measurement;
namespace MicroLab.App;

public sealed record CodecItem(VideoCodec Codec, string Name)
{
    public override string ToString() => Name;
}

public sealed record MeasurementResultRow(string Figure, string Values, string Details);

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly CaptureSession _session;
    private readonly DispatcherTimer _timer;
    private readonly AppPreferences _preferences;
    private WorkspaceTab? _trackedViewportTab;
    private WorkspaceTab? _resultsTab;
    private bool _syncing;

    public MainViewModel(CaptureSession session)
    {
        _session = session;
        _preferences = AppPreferences.Load();
        foreach (ObjectiveProfile objective in _preferences.Objectives)
            Objectives.Add(objective.Clone());
        _currentObjectiveMagnification = _preferences.CurrentObjectiveMagnification;
        _session.Settings.SnapshotDirectory = _preferences.SessionDirectory;
        _session.Settings.SnapshotPrefix = _preferences.SnapshotPrefix;
        _session.Settings.VideoResolution = _preferences.VideoResolution;
        _session.Settings.PhotoResolution = _preferences.PhotoResolution;
        _session.CameraFaulted += OnCameraFaulted;
        Presenter = new FramePresenter();
        Presenter.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(FramePresenter.Source))
                OnPropertyChanged(nameof(MiniPreviewSource));
        };
        WorkspaceTabs = [new LivePreviewTab()];
        _selectedWorkspaceTab = WorkspaceTabs[0];
        _trackedViewportTab = WorkspaceTabs[0];
        _resultsTab = WorkspaceTabs[0];
        _resultsTab.Measurements.CollectionChanged += OnMeasurementResultsCollectionChanged;
        WorkspaceTabs[0].PropertyChanged += OnTrackedViewportTabPropertyChanged;
        RefreshMeasurementResultRows();
        Codecs = [.. Enum.GetValues<VideoCodec>().Select(c => new CodecItem(c, c.DisplayName()))];
        _selectedCodec = Codecs.First(c => c.Codec == session.Settings.Codec);
        _outputDirectory = session.Settings.OutputDirectory;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => Tick(), Dispatcher.CurrentDispatcher);
        _timer.Start();
        if (!Ffmpeg.IsAvailable)
            Warning = "ffmpeg не найден: запись видео недоступна. Установите: winget install Gyan.FFmpeg";
        RefreshCameras();
    }

    public FramePresenter Presenter { get; }
    public ObservableCollection<WorkspaceTab> WorkspaceTabs { get; } = [];
    public ObservableCollection<CameraInfo> Cameras { get; } = [];
    public ObservableCollection<Resolution> Resolutions { get; } = [];
    public ObservableCollection<ObjectiveProfile> Objectives { get; } = [];
    public ObservableCollection<MeasurementResultRow> MeasurementResultRows { get; } = [];
    public bool HasMeasurementResults => MeasurementResultRows.Count > 0;
    public IReadOnlyList<CodecItem> Codecs { get; }

    [ObservableProperty] private CameraInfo? _selectedCamera;
    [ObservableProperty] private Resolution? _selectedResolution;
    [ObservableProperty] private WorkspaceTab? _selectedWorkspaceTab;
    [ObservableProperty] private int _currentObjectiveMagnification = 4;
    [ObservableProperty] private bool _isLineMeasurementMode;
    [ObservableProperty] private bool _isCircleMeasurementMode;
    [ObservableProperty] private bool _isEllipseMeasurementMode;
    [ObservableProperty] private bool _isFreeContourMeasurementMode;
    [ObservableProperty] private bool _isRectangleMeasurementMode;
    [ObservableProperty] private bool _isPolylineMeasurementMode;
    [ObservableProperty] private bool _isResultsPanelOpen = true;
    [ObservableProperty] private CodecItem _selectedCodec;
    [ObservableProperty] private string _outputDirectory;
    [ObservableProperty] private string _fpsText = "0";
    [ObservableProperty] private string _status = "Камера не открыта";
    [ObservableProperty] private string _frameInfo = "";
    [ObservableProperty] private string? _warning;
    [ObservableProperty] private string _recordInfo = "";

    [ObservableProperty] private bool _autoExposure;
    [ObservableProperty] private double _tone;
    [ObservableProperty] private double _saturation = 100;
    [ObservableProperty] private double _brightness;
    [ObservableProperty] private double _contrast = 100;
    [ObservableProperty] private double _gamma = 1;
    [ObservableProperty] private double _exposureMs;
    [ObservableProperty] private double _exposureSliderValue;
    [ObservableProperty] private double _exposureMinMs;
    [ObservableProperty] private double _exposureMaxMs = 1000;
    [ObservableProperty] private double _gain = 100;
    [ObservableProperty] private double _gainMin = 100;
    [ObservableProperty] private double _gainMax = 100;
    [ObservableProperty] private bool _gainSupported;
    [ObservableProperty] private bool _whiteBalanceSupported;
    [ObservableProperty] private bool _whiteBalanceChecked;

    public bool IsOpen => _session.Camera is not null;
    public bool IsRecording => _session.IsRecording;
    public bool CanChangeResolution => IsOpen && !IsRecording;
    public string ExposureDisplayText => FormatExposure(ExposureMs);
    public string ToneLabel => $"Тон, °: {Tone:0}";
    public string SaturationLabel => $"Насыщенность, %: {Saturation:0}";
    public string BrightnessLabel => $"Яркость: {Brightness:0}";
    public string ContrastLabel => $"Контраст, %: {Contrast:0}";
    public string GammaLabel => $"Гамма-коррекция: {Gamma:0.0}";
    public bool IsSnapshotSelected => SelectedWorkspaceTab is SnapshotTab;
    public MeasurementToolKind ActiveMeasurementTool =>
        IsLineMeasurementMode ? MeasurementToolKind.Line :
        IsCircleMeasurementMode ? MeasurementToolKind.Circle :
        IsEllipseMeasurementMode ? MeasurementToolKind.Ellipse :
        IsFreeContourMeasurementMode ? MeasurementToolKind.FreeContour :
        IsRectangleMeasurementMode ? MeasurementToolKind.Rectangle :
        IsPolylineMeasurementMode ? MeasurementToolKind.Polyline : MeasurementToolKind.None;
    public bool HasMeasurementOverlay => SelectedWorkspaceTab is { } tab &&
        (tab.Measurements.Count > 0 || tab.ScaleBarVisible);
    public string SelectedImageInfo => SelectedWorkspaceTab is SnapshotTab snapshot
        ? $"{Path.GetFileName(snapshot.Path)}    {snapshot.Image.PixelWidth} × {snapshot.Image.PixelHeight} px    {snapshot.ZoomFactor:P1}"
        : "";
    public ImageSource? MiniPreviewSource => SelectedWorkspaceTab is SnapshotTab snapshot
        ? snapshot.DisplayImage
        : Presenter.Source;
    public Rect MiniViewportRect => SelectedWorkspaceTab?.ViewportRect ?? new Rect(0, 0, 1, 1);
    public double CurrentMicrometersPerPixel
    {
        get
        {
            if (GetMeasurementImageSize() is not { } size) return 0;
            if (SelectedWorkspaceTab is SnapshotTab snapshot &&
                snapshot.Metadata is { MicrometersPerPixel: { } savedScale } &&
                double.IsFinite(savedScale) && savedScale > 0)
                return savedScale;
            return FindMicrometersPerPixel(CurrentObjectiveMagnification, size.Width, size.Height) ?? 0;
        }
    }
    public bool CanMeasureLine => CurrentMicrometersPerPixel > 0;
    public int MeasurementSignificantDigits => _preferences.MeasurementSignificantDigits;
    public Color MeasurementLineColor => ParseColorHex(_preferences.MeasurementLineColorHex);
    public double ScaleBarLengthMicrometers => _preferences.ScaleBarLengthMicrometers;
    public string LineMeasurementToolTip => CanMeasureLine
        ? "Нарисуйте линию: нажмите левую кнопку в начале, отпустите в конце."
        : $"Сначала откалибруйте объектив {CurrentObjectiveMagnification}× на любом разрешении.";

    private (int Width, int Height)? GetMeasurementImageSize()
    {
        if (SelectedWorkspaceTab is SnapshotTab snapshot)
            return (snapshot.Image.PixelWidth, snapshot.Image.PixelHeight);
        using var lease = _session.Camera?.AcquireLatestFrame();
        return lease is null ? null : (lease.Frame.Width, lease.Frame.Height);
    }

    private double? FindMicrometersPerPixel(int objective, int width, int height)
    {
        var records = _preferences.Calibrations
            .Where(record => record.ObjectiveMagnification == objective && record.Width > 0 && record.Height > 0 &&
                double.IsFinite(record.MicrometersPerPixel) && record.MicrometersPerPixel > 0)
            .OrderByDescending(record => record.CalibratedAt)
            .ToArray();
        var exact = records.FirstOrDefault(record => record.Width == width && record.Height == height);
        if (exact is not null) return exact.MicrometersPerPixel;

        // Если разрешение отличается, пересчитываем масштаб по оси X:
        // при увеличении числа пикселей по X размер пикселя в мкм уменьшается.
        var reference = records
            .OrderBy(record => Math.Abs(Math.Log((double)record.Width / width)))
            .ThenByDescending(record => record.CalibratedAt)
            .FirstOrDefault();
        return reference is null ? null : reference.MicrometersPerPixel * reference.Width / width;
    }

    private void NotifyCalibrationState()
    {
        OnPropertyChanged(nameof(CurrentMicrometersPerPixel));
        OnPropertyChanged(nameof(CanMeasureLine));
        OnPropertyChanged(nameof(LineMeasurementToolTip));
        if (!CanMeasureLine)
        {
            IsLineMeasurementMode = false;
            IsCircleMeasurementMode = false;
            IsEllipseMeasurementMode = false;
            IsFreeContourMeasurementMode = false;
            IsRectangleMeasurementMode = false;
            IsPolylineMeasurementMode = false;
        }
    }

    partial void OnIsLineMeasurementModeChanged(bool value)
    {
        if (value)
        {
            IsCircleMeasurementMode = false;
            IsEllipseMeasurementMode = false;
            IsFreeContourMeasurementMode = false;
            IsRectangleMeasurementMode = false;
            IsPolylineMeasurementMode = false;
        }
        OnPropertyChanged(nameof(ActiveMeasurementTool));
    }

    partial void OnIsCircleMeasurementModeChanged(bool value)
    {
        if (value)
        {
            IsLineMeasurementMode = false;
            IsEllipseMeasurementMode = false;
            IsFreeContourMeasurementMode = false;
            IsRectangleMeasurementMode = false;
            IsPolylineMeasurementMode = false;
        }
        OnPropertyChanged(nameof(ActiveMeasurementTool));
    }

    partial void OnIsEllipseMeasurementModeChanged(bool value)
    {
        if (value)
        {
            IsLineMeasurementMode = false;
            IsCircleMeasurementMode = false;
            IsFreeContourMeasurementMode = false;
            IsRectangleMeasurementMode = false;
            IsPolylineMeasurementMode = false;
        }
        OnPropertyChanged(nameof(ActiveMeasurementTool));
    }

    partial void OnIsFreeContourMeasurementModeChanged(bool value)
    {
        if (value)
        {
            IsLineMeasurementMode = false;
            IsCircleMeasurementMode = false;
            IsEllipseMeasurementMode = false;
            IsRectangleMeasurementMode = false;
            IsPolylineMeasurementMode = false;
        }
        OnPropertyChanged(nameof(ActiveMeasurementTool));
    }

    partial void OnIsRectangleMeasurementModeChanged(bool value)
    {
        if (value)
        {
            IsLineMeasurementMode = false;
            IsCircleMeasurementMode = false;
            IsEllipseMeasurementMode = false;
            IsFreeContourMeasurementMode = false;
            IsPolylineMeasurementMode = false;
        }
        OnPropertyChanged(nameof(ActiveMeasurementTool));
    }

    partial void OnIsPolylineMeasurementModeChanged(bool value)
    {
        if (value)
        {
            IsLineMeasurementMode = false;
            IsCircleMeasurementMode = false;
            IsEllipseMeasurementMode = false;
            IsFreeContourMeasurementMode = false;
            IsRectangleMeasurementMode = false;
        }
        OnPropertyChanged(nameof(ActiveMeasurementTool));
    }

    partial void OnCurrentObjectiveMagnificationChanged(int value)
    {
        _preferences.CurrentObjectiveMagnification = value;
        _preferences.Save();
        NotifyCalibrationState();
    }

    private void NotifyState()
    {
        OnPropertyChanged(nameof(IsOpen));
        OnPropertyChanged(nameof(IsRecording));
        OnPropertyChanged(nameof(CanChangeResolution));
        OpenCommand.NotifyCanExecuteChanged();
        CloseCommand.NotifyCanExecuteChanged();
        ToggleRecordCommand.NotifyCanExecuteChanged();
        SnapshotCommand.NotifyCanExecuteChanged();
        NotifyCalibrationState();
    }

    [RelayCommand]
    private void RefreshCameras()
    {
        Cameras.Clear();
        try
        {
            foreach (var c in _session.FindCameras()) Cameras.Add(c);
        }
        catch (Exception ex)
        {
            Warning = "Ошибка поиска камер: " + ex.Message;
        }
        var preferredCamera = Cameras.FirstOrDefault(c =>
            c.Provider == _preferences.CameraProvider && c.Id == _preferences.CameraId);
        SelectedCamera = preferredCamera ?? Cameras.FirstOrDefault();
        if (Cameras.Count == 0) Status = "Камеры не найдены. Проверьте подключение и драйвер ToupTek (или запустите с --sim).";
        OpenCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedCameraChanged(CameraInfo? value)
    {
        OpenCommand.NotifyCanExecuteChanged();
        if (value is not null)
        {
            _preferences.CameraProvider = value.Provider;
            _preferences.CameraId = value.Id;
            _preferences.Save();
            if (!IsRecording) OpenCommand.Execute(null);
        }
    }

    public void OpenCameraFromSettings(CameraInfo? camera, Resolution? videoResolution, Resolution? photoResolution)
    {
        if (camera is null || IsRecording) return;
        if (videoResolution is { } video && camera.Resolutions.Contains(video))
            _session.Settings.VideoResolution = video;
        if (photoResolution is { } photo && camera.Resolutions.Contains(photo))
            _session.Settings.PhotoResolution = photo;

        if (SameCamera(SelectedCamera, camera))
        {
            if (!IsOpen)
            {
                OpenCommand.Execute(null);
            }
            else if (videoResolution is { } selectedVideo && selectedVideo != _session.Camera?.CurrentResolution)
            {
                _session.ChangeResolution(selectedVideo);
                _syncing = true;
                SelectedResolution = selectedVideo;
                _syncing = false;
            }
            return;
        }
        SelectedCamera = camera;
    }

    partial void OnSelectedWorkspaceTabChanged(WorkspaceTab? value)
    {
        if (_resultsTab is not null)
            _resultsTab.Measurements.CollectionChanged -= OnMeasurementResultsCollectionChanged;
        _resultsTab = value;
        if (_resultsTab is not null)
            _resultsTab.Measurements.CollectionChanged += OnMeasurementResultsCollectionChanged;
        RefreshMeasurementResultRows();

        if (_trackedViewportTab is not null)
            _trackedViewportTab.PropertyChanged -= OnTrackedViewportTabPropertyChanged;
        _trackedViewportTab = value;
        if (_trackedViewportTab is not null)
            _trackedViewportTab.PropertyChanged += OnTrackedViewportTabPropertyChanged;

        OnPropertyChanged(nameof(IsSnapshotSelected));
        OnPropertyChanged(nameof(SelectedImageInfo));
        OnPropertyChanged(nameof(MiniPreviewSource));
        OnPropertyChanged(nameof(MiniViewportRect));
        OnPropertyChanged(nameof(ScaleBarLengthMicrometers));
        NotifyCalibrationState();
        RefreshSelectedSnapshotColorAdjustment();
    }

    private void OnMeasurementResultsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        RefreshMeasurementResultRows();

    private void RefreshMeasurementResultRows()
    {
        MeasurementResultRows.Clear();
        if (SelectedWorkspaceTab is not { } tab)
        {
            OnPropertyChanged(nameof(HasMeasurementResults));
            return;
        }

        var indices = new Dictionary<Type, int>();
        foreach (IMeasurementFigure figure in tab.Measurements)
        {
            int index = indices.TryGetValue(figure.GetType(), out int previous) ? previous + 1 : 1;
            indices[figure.GetType()] = index;
            MeasurementResultRow? row = figure switch
            {
                LineMeasurement line => new($"Линия {index}",
                    $"{FormatLength(line.DistanceMicrometers)} мкм",
                    $"Наклон: {FormatAngle(GetLineAngleRadians(line))}°"),
                CircleMeasurement circle => new($"Окружность {index}",
                    $"R = {FormatLength(circle.RadiusMicrometers)} мкм",
                    $"Площадь: {FormatArea(Math.PI * circle.RadiusMicrometers * circle.RadiusMicrometers)} мкм²\n" +
                    $"Периметр: {FormatLength(2 * Math.PI * circle.RadiusMicrometers)} мкм"),
                EllipseMeasurement ellipse => new($"Эллипс {index}",
                    $"{FormatLength(2 * ellipse.SemiAxis1Micrometers)} × {FormatLength(2 * ellipse.SemiAxis2Micrometers)} мкм",
                    $"Угол: {FormatAngle(ellipse.AngleRadians)}°\n" +
                    $"Площадь: {FormatArea(Math.PI * ellipse.SemiAxis1Micrometers * ellipse.SemiAxis2Micrometers)} мкм²\n" +
                    $"Периметр: {FormatLength(EllipsePerimeter(ellipse.SemiAxis1Micrometers, ellipse.SemiAxis2Micrometers))} мкм"),
                FreeContourMeasurement contour => new($"Контур {index}",
                    $"Площадь: {FormatArea(contour.AreaMicrometersSquared)} мкм²",
                    $"Периметр: {FormatContourPerimeter(contour)} мкм"),
                RectangleMeasurement rectangle => new($"Прямоугольник {index}",
                    $"{FormatLength(rectangle.WidthMicrometers)} × {FormatLength(rectangle.HeightMicrometers)} мкм",
                    $"Наклон: {FormatAngle(rectangle.AngleRadians)}°\n" +
                    $"Площадь: {FormatArea(rectangle.WidthMicrometers * rectangle.HeightMicrometers)} мкм²\n" +
                    $"Периметр: {FormatLength(2 * (rectangle.WidthMicrometers + rectangle.HeightMicrometers))} мкм"),
                PolylineMeasurement polyline => new($"Ломаная {index}",
                    $"{FormatLength(polyline.LengthMicrometers)} мкм", ""),
                _ => null,
            };
            if (row is not null) MeasurementResultRows.Add(row);
        }
        OnPropertyChanged(nameof(HasMeasurementResults));
    }

    private double GetLineAngleRadians(LineMeasurement line)
    {
        double dx = line.EndX - line.StartX;
        double dy = line.EndY - line.StartY;
        if (GetMeasurementImageSize() is { } size)
        {
            dx *= size.Width;
            dy *= size.Height;
        }
        return Math.Atan2(dy, dx);
    }

    private string FormatContourPerimeter(FreeContourMeasurement contour)
    {
        if (contour.Vertices.Length < 3 || GetMeasurementImageSize() is not { } size ||
            !double.IsFinite(CurrentMicrometersPerPixel) || CurrentMicrometersPerPixel <= 0)
            return "—";
        double perimeterPixels = 0;
        for (int i = 0; i < contour.Vertices.Length; i++)
        {
            var a = contour.Vertices[i];
            var b = contour.Vertices[(i + 1) % contour.Vertices.Length];
            double dx = (b.X - a.X) * size.Width;
            double dy = (b.Y - a.Y) * size.Height;
            perimeterPixels += Math.Sqrt(dx * dx + dy * dy);
        }
        return FormatLength(perimeterPixels * CurrentMicrometersPerPixel);
    }

    private static double EllipsePerimeter(double semiAxis1, double semiAxis2)
    {
        double sum = semiAxis1 + semiAxis2;
        if (!double.IsFinite(semiAxis1) || !double.IsFinite(semiAxis2) || semiAxis1 <= 0 || semiAxis2 <= 0 || sum <= 0)
            return 0;
        double difference = semiAxis1 - semiAxis2;
        double h = difference * difference / (sum * sum);
        return Math.PI * sum * (1 + 3 * h / (10 + Math.Sqrt(4 - 3 * h)));
    }

    private string FormatLength(double value) => FormatMeasurementValue(value);
    private string FormatArea(double value) => FormatMeasurementValue(value);
    private string FormatAngle(double radians)
    {
        double degrees = radians * 180 / Math.PI % 180;
        if (degrees < 0) degrees += 180;
        return FormatMeasurementValue(degrees);
    }

    private string FormatMeasurementValue(double value)
    {
        if (!double.IsFinite(value) || value <= 0) return "0";
        int digits = Math.Clamp(_preferences.MeasurementSignificantDigits, 2, 4);
        int exponent = (int)Math.Floor(Math.Log10(value));
        int decimalPlaces = digits - 1 - exponent;
        if (decimalPlaces < 0)
        {
            double unit = Math.Pow(10, -decimalPlaces);
            return (Math.Round(value / unit, MidpointRounding.AwayFromZero) * unit)
                .ToString("0", CultureInfo.CurrentCulture);
        }
        decimalPlaces = Math.Clamp(decimalPlaces, 0, 15);
        double rounded = Math.Round(value, decimalPlaces, MidpointRounding.AwayFromZero);
        if (rounded >= Math.Pow(10, exponent + 1))
        {
            exponent++;
            decimalPlaces = digits - 1 - exponent;
            if (decimalPlaces < 0)
            {
                double unit = Math.Pow(10, -decimalPlaces);
                return (Math.Round(value / unit, MidpointRounding.AwayFromZero) * unit)
                    .ToString("0", CultureInfo.CurrentCulture);
            }
            decimalPlaces = Math.Clamp(decimalPlaces, 0, 15);
            rounded = Math.Round(value, decimalPlaces, MidpointRounding.AwayFromZero);
        }
        string format = decimalPlaces == 0 ? "0" : "0." + new string('0', decimalPlaces);
        return rounded.ToString(format, CultureInfo.CurrentCulture);
    }

    public void SaveMeasurementResultsCsv(string path)
    {
        if (MeasurementResultRows.Count == 0)
            throw new InvalidOperationException("Нет измерений для экспорта.");
        var csv = new StringBuilder("Фигура;Значение;Дополнительно\r\n");
        foreach (MeasurementResultRow row in MeasurementResultRows)
            csv.Append(CsvField(row.Figure)).Append(';')
                .Append(CsvField(row.Values)).Append(';')
                .Append(CsvField(row.Details)).Append("\r\n");
        File.WriteAllText(Path.GetFullPath(path), csv.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string CsvField(string value) =>
        "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private void OnTrackedViewportTabPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkspaceTab.ViewportRect))
            OnPropertyChanged(nameof(MiniViewportRect));
        else if (e.PropertyName == nameof(SnapshotTab.DisplayImage))
            OnPropertyChanged(nameof(MiniPreviewSource));
    }

    private bool CanOpen() => SelectedCamera is not null && !IsRecording;

    [RelayCommand(CanExecute = nameof(CanOpen))]
    private void Open()
    {
        if (SelectedCamera is not { } selected) return;

        Presenter.Attach(null);
        try
        {
            var cam = _session.Open(selected);
            if (cam.Controls is { } controls)
                controls.AutoExposure = _preferences.AutoExposureOnStartup;
            Presenter.Attach(cam);
            _syncing = true;
            Resolutions.Clear();
            foreach (var r in cam.Info.Resolutions.Distinct().OrderBy(r => r.Area).ThenBy(r => r.Width))
                Resolutions.Add(r);
            SelectedResolution = cam.CurrentResolution;
            _session.Settings.VideoResolution = cam.CurrentResolution;
            _syncing = false;
            Warning = _session.MinResolutionSupported
                ? (Ffmpeg.IsAvailable ? null : Warning)
                : $"Камера не поддерживает {_session.Settings.MinWidth}x{_session.Settings.MinHeight}; показаны все разрешения.";
            cam.ExposureChanged += (_, _) => App.Current.Dispatcher.BeginInvoke(LoadControls);
            LoadControls();
            Status = $"Открыта: {cam.Info.Name}";
        }
        catch (Exception ex)
        {
            _syncing = false;
            Presenter.Attach(null);
            _session.Close();
            Resolutions.Clear();
            SelectedResolution = null;
            Status = $"Не удалось открыть камеру «{selected.Name}»";
            Warning = "Ошибка подключения к камере: " + ex.Message;
        }
        NotifyState();
    }

    private bool CanClose() => IsOpen;

    [RelayCommand(CanExecute = nameof(CanClose))]
    private void Close()
    {
        Presenter.Attach(null);
        _session.Close();
        Resolutions.Clear();
        Status = "Камера закрыта";
        FrameInfo = "";
        RecordInfo = "";
        NotifyState();
    }

    partial void OnSelectedResolutionChanged(Resolution? value)
    {
        if (_syncing || value is null || !IsOpen || value == _session.Camera!.CurrentResolution) return;
        _session.ChangeResolution(value.Value);
        _session.Settings.VideoResolution = value;
        _preferences.VideoResolution = value;
        _preferences.Save();
        NotifyCalibrationState();
    }

    private void LoadControls()
    {
        var c = _session.Camera?.Controls;
        if (c is null) return;
        _syncing = true;
        try
        {
            var (min, max) = c.ExposureTimeRange;
            ExposureMinMs = min / 1000.0;
            ExposureMaxMs = Math.Min(max / 1000.0, 2000);
            ExposureMs = c.ExposureTimeUs / 1000.0;
            ExposureSliderValue = ExposureToSlider(ExposureMs, ExposureMinMs, ExposureMaxMs);
            AutoExposure = c.AutoExposure;
            GainSupported = c.GainRange is not null;
            if (c.GainRange is { } g) { GainMin = g.Min; GainMax = g.Max; Gain = c.Gain; }
            WhiteBalanceSupported = c.SupportsWhiteBalance;
            WhiteBalanceChecked = false;
        }
        finally { _syncing = false; }
    }

    partial void OnAutoExposureChanged(bool value)
    {
        if (_syncing || _session.Camera?.Controls is not { } c) return;
        c.AutoExposure = value;
    }

    partial void OnToneChanged(double value)
    {
        OnPropertyChanged(nameof(ToneLabel));
        ApplyColorAdjustment();
    }

    partial void OnSaturationChanged(double value)
    {
        OnPropertyChanged(nameof(SaturationLabel));
        ApplyColorAdjustment();
    }

    partial void OnBrightnessChanged(double value)
    {
        OnPropertyChanged(nameof(BrightnessLabel));
        ApplyColorAdjustment();
    }

    partial void OnContrastChanged(double value)
    {
        OnPropertyChanged(nameof(ContrastLabel));
        ApplyColorAdjustment();
    }

    partial void OnGammaChanged(double value)
    {
        OnPropertyChanged(nameof(GammaLabel));
        ApplyColorAdjustment();
    }

    private ColorAdjustment CurrentColorAdjustment => new(Tone, Saturation, Brightness, Contrast, Gamma);

    private void ApplyColorAdjustment()
    {
        var adjustment = CurrentColorAdjustment;
        Presenter.SetColorAdjustment(adjustment);
        RefreshSelectedSnapshotColorAdjustment(adjustment);
    }

    private void RefreshSelectedSnapshotColorAdjustment(ColorAdjustment? adjustment = null)
    {
        if (SelectedWorkspaceTab is not SnapshotTab snapshot) return;
        snapshot.DisplayImage = ColorAdjustmentProcessor.TransformBitmapSource(
            snapshot.Image, adjustment ?? CurrentColorAdjustment);
    }

    partial void OnExposureSliderValueChanged(double value)
    {
        if (_syncing) return;
        double exposure = SliderToExposure(value, ExposureMinMs, ExposureMaxMs);
        exposure = Math.Clamp(RoundToOneSignificantDigit(exposure), ExposureMinMs, ExposureMaxMs);
        ExposureMs = exposure;

        double snappedPosition = ExposureToSlider(exposure, ExposureMinMs, ExposureMaxMs);
        if (Math.Abs(ExposureSliderValue - snappedPosition) > 0.01)
        {
            _syncing = true;
            ExposureSliderValue = snappedPosition;
            _syncing = false;
        }
    }

    partial void OnExposureMsChanged(double value)
    {
        OnPropertyChanged(nameof(ExposureDisplayText));
        if (_syncing || AutoExposure || _session.Camera?.Controls is not { } c) return;
        c.ExposureTimeUs = (uint)Math.Max(1, value * 1000);
    }

    private static double SliderToExposure(double sliderValue, double minMs, double maxMs)
    {
        minMs = Math.Max(minMs, 0.001);
        if (maxMs <= minMs) return minMs;
        double position = Math.Clamp(sliderValue / 100.0, 0, 1);
        double pivot = Math.Clamp(30, minMs, maxMs);
        if (pivot <= minMs || pivot >= maxMs)
            return Math.Exp(Math.Log(minMs) + position * (Math.Log(maxMs) - Math.Log(minMs)));

        double logMin = Math.Log(minMs);
        double logPivot = Math.Log(pivot);
        double logMax = Math.Log(maxMs);
        return position <= 0.5
            ? Math.Exp(logMin + position * 2 * (logPivot - logMin))
            : Math.Exp(logPivot + (position - 0.5) * 2 * (logMax - logPivot));
    }

    private static double ExposureToSlider(double exposureMs, double minMs, double maxMs)
    {
        minMs = Math.Max(minMs, 0.001);
        if (maxMs <= minMs) return 0;
        double exposure = Math.Clamp(exposureMs, minMs, maxMs);
        double pivot = Math.Clamp(30, minMs, maxMs);
        if (pivot <= minMs || pivot >= maxMs)
            return 100 * (Math.Log(exposure) - Math.Log(minMs)) / (Math.Log(maxMs) - Math.Log(minMs));

        if (exposure <= pivot)
            return 50 * (Math.Log(exposure) - Math.Log(minMs)) / (Math.Log(pivot) - Math.Log(minMs));
        return 50 + 50 * (Math.Log(exposure) - Math.Log(pivot)) / (Math.Log(maxMs) - Math.Log(pivot));
    }

    private static double RoundToOneSignificantDigit(double value)
    {
        if (!double.IsFinite(value) || value <= 0) return 0;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
        return Math.Round(value / magnitude, MidpointRounding.AwayFromZero) * magnitude;
    }

    private static string FormatExposure(double milliseconds)
    {
        double rounded = RoundToOneSignificantDigit(milliseconds);
        if (rounded <= 0) return "0";
        int exponent = (int)Math.Floor(Math.Log10(rounded));
        int decimals = Math.Max(0, -exponent);
        string format = decimals == 0 ? "0" : "0." + new string('0', decimals);
        return rounded.ToString(format, System.Globalization.CultureInfo.CurrentCulture);
    }

    partial void OnWhiteBalanceCheckedChanged(bool value)
    {
        if (!_syncing && value && _session.Camera?.Controls is { SupportsWhiteBalance: true } controls)
            controls.WhiteBalanceOnce();
    }

    partial void OnGainChanged(double value)
    {
        if (_syncing || _session.Camera?.Controls is not { } c || !GainSupported) return;
        c.Gain = (ushort)Math.Round(value);
    }

    private bool CanRecord() => IsOpen && (IsRecording || Ffmpeg.IsAvailable);

    [RelayCommand(CanExecute = nameof(CanRecord))]
    private void ToggleRecord()
    {
        if (IsRecording)
        {
            var r = _session.StopRecording();
            RecordInfo = $"Сохранено: {Path.GetFileName(r.Path)} ({r.Duration:mm\\:ss}, кадров {r.Frames}, повторов {r.RepeatedFrames})";
            Status = "Запись сохранена: " + r.Path;
        }
        else
        {
            ApplySettings();
            var rec = _session.StartRecording();
            Status = $"Запись: {rec.Options.Path}  ({rec.Options.Width}x{rec.Options.Height}, {rec.Options.Fps:0.##} к/с)";
        }
        NotifyState();
    }

    private bool CanSnapshot() => IsOpen;

    [RelayCommand(CanExecute = nameof(CanSnapshot))]
    private void Snapshot() => SaveCurrentFrame();

    public void OpenImage(string path)
    {
        string fullPath = Path.GetFullPath(path);
        SnapshotTab? alreadyOpen = WorkspaceTabs.OfType<SnapshotTab>()
            .FirstOrDefault(tab => string.Equals(Path.GetFullPath(tab.Path), fullPath, StringComparison.OrdinalIgnoreCase));
        if (alreadyOpen is not null)
        {
            SelectedWorkspaceTab = alreadyOpen;
            Status = "Файл уже открыт: " + Path.GetFileName(fullPath);
            return;
        }

        ImageDocumentMetadata? metadata = ImageSidecarStore.Load(fullPath);
        string imageSourcePath = ResolveCleanImagePath(fullPath, metadata) ?? fullPath;
        if (metadata?.GraphicsFlattened == true && imageSourcePath == fullPath)
            Warning = "Не найден исходный снимок для этого файла с наложенной графикой; отображается сохранённая копия.";
        var image = LoadImage(imageSourcePath);
        if (metadata is not null)
        {
            if (metadata.ImageWidth <= 0) metadata.ImageWidth = image.PixelWidth;
            if (metadata.ImageHeight <= 0) metadata.ImageHeight = image.PixelHeight;
        }
        var tab = new SnapshotTab(fullPath, image, metadata);
        tab.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SnapshotTab.ZoomFactor) && ReferenceEquals(SelectedWorkspaceTab, tab))
                OnPropertyChanged(nameof(SelectedImageInfo));
        };
        if (metadata is { ObjectiveMagnification: > 0 } &&
            Objectives.Any(item => item.Magnification == metadata.ObjectiveMagnification))
            CurrentObjectiveMagnification = metadata.ObjectiveMagnification;
        if (metadata is not null)
        {
            foreach (var figure in metadata.Measurements)
                tab.Measurements.Add(figure);
            if (metadata.ScaleBar is { } scaleBar)
            {
                tab.ScaleBarVisible = scaleBar.Visible;
                if (scaleBar.X is { } x && scaleBar.Y is { } y)
                    tab.ScaleBarPosition = new Point(x, y);
            }
        }
        WorkspaceTabs.Add(tab);
        SelectedWorkspaceTab = tab;
        Status = "Открыто: " + Path.GetFileName(fullPath);
    }

    public string SaveSelected(string? targetPath = null, bool overlayGraphics = false)
    {
        if (SelectedWorkspaceTab is SnapshotTab snapshot)
            return SaveSnapshot(snapshot, targetPath, overlayGraphics);
        if (SelectedWorkspaceTab is LivePreviewTab)
            return SaveCurrentFrame(targetPath, overlayGraphics);
        throw new InvalidOperationException("Нет активной вкладки для сохранения.");
    }

    private string SaveCurrentFrame(string? targetPath = null, bool overlayGraphics = false)
    {
        ApplySettings();
        using var frameLease = _session.CapturePhotoFrame();
        var frame = frameLease.Frame;
        string path;
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            string directory = string.IsNullOrWhiteSpace(_session.Settings.SnapshotDirectory)
                ? _session.Settings.OutputDirectory
                : _session.Settings.SnapshotDirectory;
            string prefix = new string(_preferences.SnapshotPrefix
                .Where(c => !Path.GetInvalidFileNameChars().Contains(c)).ToArray()).Trim();
            if (string.IsNullOrWhiteSpace(prefix)) prefix = "snap";
            path = Path.Combine(directory, $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss_fff}{SnapshotExtension}");
        }
        else
        {
            path = Path.GetFullPath(targetPath);
        }

        BitmapSource originalImage = CreateFrameBitmap(frame);
        WorkspaceTab? sourceTab = SelectedWorkspaceTab is LivePreviewTab ? SelectedWorkspaceTab : null;
        bool shouldFlatten = overlayGraphics && sourceTab is not null &&
            (sourceTab.Measurements.Count > 0 || sourceTab.ScaleBarVisible);
        BitmapSource imageToSave = shouldFlatten
            ? ComposeOverlay(originalImage, sourceTab!)
            : originalImage;
        string? originalCompanion = null;
        if (shouldFlatten)
        {
            originalCompanion = FindOriginalCompanionPath(path);
            SaveBitmap(originalImage, originalCompanion);
        }
        SaveBitmap(imageToSave, path);
        var metadata = CreateImageDocumentMetadata(path, sourceTab, frame.Width, frame.Height, frame);
        if (originalCompanion is not null)
        {
            metadata.GraphicsFlattened = true;
            metadata.OriginalImageFileName = Path.GetFileName(originalCompanion);
        }
        ImageSidecarStore.Save(path, metadata);
        OpenImage(path);
        Status = "Снимок сохранён: " + Path.GetFileName(path);
        return path;
    }

    private static BitmapSource CreateFrameBitmap(Frame frame)
    {
        var format = frame.Format switch
        {
            MicroLab.Core.PixelFormat.Gray8 => System.Windows.Media.PixelFormats.Gray8,
            MicroLab.Core.PixelFormat.Bgr24 => System.Windows.Media.PixelFormats.Bgr24,
            _ => System.Windows.Media.PixelFormats.Bgr32,
        };
        var bitmap = BitmapSource.Create(frame.Width, frame.Height, 96, 96, format, null, frame.Data, frame.Stride);
        bitmap.Freeze();
        return bitmap;
    }

    private string SaveSnapshot(SnapshotTab snapshot, string? targetPath, bool overlayGraphics)
    {
        string path = Path.GetFullPath(targetPath ?? snapshot.Path);
        bool samePath = string.Equals(Path.GetFullPath(snapshot.Path), path, StringComparison.OrdinalIgnoreCase);
        bool shouldFlatten = overlayGraphics && (snapshot.Measurements.Count > 0 || snapshot.ScaleBarVisible);
        string? originalCompanion = null;
        if (shouldFlatten)
        {
            string? existingOriginal = ResolveCleanImagePath(snapshot.Path, snapshot.Metadata);
            originalCompanion = existingOriginal is not null && samePath
                ? existingOriginal
                : FindOriginalCompanionPath(path, snapshot);
            string sourceImagePath = ResolveCleanImagePath(snapshot.Path, snapshot.Metadata) ?? snapshot.Path;
            if (!string.Equals(Path.GetFullPath(sourceImagePath), Path.GetFullPath(originalCompanion), StringComparison.OrdinalIgnoreCase))
            {
                if (existingOriginal is not null &&
                    string.Equals(Path.GetExtension(existingOriginal), Path.GetExtension(originalCompanion), StringComparison.OrdinalIgnoreCase))
                    File.Copy(existingOriginal, originalCompanion, overwrite: false);
                else
                    SaveBitmap(snapshot.Image, originalCompanion);
            }
            SaveBitmap(ComposeOverlay(snapshot.Image, snapshot), path);
        }
        else if (!samePath || snapshot.Metadata?.GraphicsFlattened == true)
        {
            string? sourcePath = ResolveCleanImagePath(snapshot.Path, snapshot.Metadata) ?? snapshot.Path;
            if (!string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase) &&
                File.Exists(sourcePath) &&
                string.Equals(Path.GetExtension(sourcePath), Path.GetExtension(path), StringComparison.OrdinalIgnoreCase))
                File.Copy(sourcePath, path, overwrite: true);
            else
                SaveBitmap(snapshot.Image, path);
        }

        var metadata = CreateImageDocumentMetadata(path, snapshot, snapshot.Image.PixelWidth,
            snapshot.Image.PixelHeight, frame: null);
        metadata.GraphicsFlattened = originalCompanion is not null;
        metadata.OriginalImageFileName = originalCompanion is null ? null : Path.GetFileName(originalCompanion);
        ImageSidecarStore.Save(path, metadata);
        snapshot.Metadata = metadata;
        if (!samePath) OpenImage(path);
        Status = shouldFlatten
            ? "Снимок сохранён с наложенной графикой: " + Path.GetFileName(path)
            : "Снимок и измерения сохранены: " + Path.GetFileName(path);
        return path;
    }

    private static string? ResolveCleanImagePath(string imagePath, ImageDocumentMetadata? metadata)
    {
        if (metadata is not { GraphicsFlattened: true, OriginalImageFileName: { Length: > 0 } fileName } ||
            !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal))
            return null;
        string imageDirectory = Path.GetDirectoryName(Path.GetFullPath(imagePath))!;
        string candidate = Path.GetFullPath(Path.Combine(imageDirectory, fileName));
        if (string.Equals(candidate, Path.GetFullPath(imagePath), StringComparison.OrdinalIgnoreCase))
            return null;
        return File.Exists(candidate) ? candidate : null;
    }

    private static string FindOriginalCompanionPath(string outputPath, SnapshotTab? snapshot = null)
    {
        string fullOutputPath = Path.GetFullPath(outputPath);
        string? existingOriginal = snapshot is null ? null : ResolveCleanImagePath(snapshot.Path, snapshot.Metadata);
        string directory = Path.GetDirectoryName(fullOutputPath)!;
        string stem = Path.GetFileNameWithoutExtension(fullOutputPath);
        string extension = Path.GetExtension(fullOutputPath);
        for (int suffix = 1; ; suffix++)
        {
            string name = suffix == 1 ? $"{stem}.original{extension}" : $"{stem}.original-{suffix}{extension}";
            string candidate = Path.Combine(directory, name);
            if (existingOriginal is not null &&
                string.Equals(Path.GetFullPath(candidate), Path.GetFullPath(existingOriginal), StringComparison.OrdinalIgnoreCase))
                return candidate;
            if (!File.Exists(candidate)) return candidate;
        }
    }

    private BitmapSource ComposeOverlay(BitmapSource image, WorkspaceTab tab)
    {
        if (tab.Measurements.Count == 0 && !tab.ScaleBarVisible) return image;
        int objective = tab is SnapshotTab snapshotWithMetadata &&
            snapshotWithMetadata.Metadata is { ObjectiveMagnification: > 0 } metadata
                ? metadata.ObjectiveMagnification
                : CurrentObjectiveMagnification;
        double micrometersPerPixel = tab is SnapshotTab measuredSnapshot &&
            measuredSnapshot.Metadata?.MicrometersPerPixel is { } savedScale &&
            double.IsFinite(savedScale) && savedScale > 0
                ? savedScale
                : FindMicrometersPerPixel(objective, image.PixelWidth, image.PixelHeight) ?? 0;
        return MeasurementOverlayRenderer.Compose(image, tab, micrometersPerPixel,
            MeasurementLineColor, MeasurementSignificantDigits, ScaleBarLengthMicrometers);
    }

    private ImageDocumentMetadata CreateImageDocumentMetadata(
        string path, WorkspaceTab? tab, int width, int height, Frame? frame)
    {
        var savedMetadata = (tab as SnapshotTab)?.Metadata;
        int objective = savedMetadata is { ObjectiveMagnification: > 0 }
            ? savedMetadata.ObjectiveMagnification
            : CurrentObjectiveMagnification;
        double? scale = savedMetadata?.MicrometersPerPixel is { } savedScale &&
            double.IsFinite(savedScale) && savedScale > 0
                ? savedScale
                : FindMicrometersPerPixel(objective, width, height);

        CameraSettingsSnapshot? camera = savedMetadata?.Camera;
        if (frame is not null)
        {
            var controls = _session.Camera?.Controls;
            camera = new CameraSettingsSnapshot(
                SelectedCamera?.Provider,
                SelectedCamera?.Id,
                SelectedCamera?.Name,
                frame.Width,
                frame.Height,
                frame.Format,
                frame.Timestamp,
                controls?.AutoExposure,
                controls is null ? null : controls.ExposureTimeUs / 1000.0,
                controls is null ? null : controls.Gain);
        }

        ScaleBarSnapshot? scaleBar = tab is null ? null : new ScaleBarSnapshot(
            tab.ScaleBarVisible, tab.ScaleBarPosition?.X, tab.ScaleBarPosition?.Y, ScaleBarLengthMicrometers);
        return new ImageDocumentMetadata
        {
            ImageFileName = Path.GetFileName(path),
            ImageWidth = width,
            ImageHeight = height,
            SavedAt = DateTimeOffset.Now,
            ObjectiveMagnification = objective,
            MicrometersPerPixel = scale,
            Camera = camera,
            Measurements = tab?.Measurements.ToList() ?? [],
            ScaleBar = scaleBar,
        };
    }

    private static BitmapImage LoadImage(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(Path.GetFullPath(path));
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static void SaveBitmap(BitmapSource image, string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        BitmapEncoder encoder = extension switch
        {
            ".jpg" or ".jpeg" => new JpegBitmapEncoder(),
            ".bmp" => new BmpBitmapEncoder(),
            ".tif" or ".tiff" => new TiffBitmapEncoder(),
            _ => new PngBitmapEncoder(),
        };
        encoder.Frames.Add(BitmapFrame.Create(image));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        encoder.Save(stream);
    }

    [RelayCommand]
    private void CloseSnapshotTab(WorkspaceTab? tab)
    {
        if (tab is not SnapshotTab || !WorkspaceTabs.Contains(tab)) return;
        int index = WorkspaceTabs.IndexOf(tab);
        WorkspaceTabs.Remove(tab);
        if (ReferenceEquals(SelectedWorkspaceTab, tab))
            SelectedWorkspaceTab = WorkspaceTabs[Math.Clamp(index - 1, 0, WorkspaceTabs.Count - 1)];
    }

    [RelayCommand]
    private void OpenFolder()
    {
        Directory.CreateDirectory(OutputDirectory);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{OutputDirectory}\"") { UseShellExecute = true });
    }

    public void SetOutputDirectory(string dir) => OutputDirectory = dir;

    public BitmapSource? GetCalibrationImage()
    {
        if (SelectedWorkspaceTab is SnapshotTab snapshot) return snapshot.Image;
        using var lease = _session.Camera?.AcquireLatestFrame();
        if (lease is null) return null;
        var frame = lease.Frame;
        var format = frame.Format switch
        {
            MicroLab.Core.PixelFormat.Gray8 => System.Windows.Media.PixelFormats.Gray8,
            MicroLab.Core.PixelFormat.Bgr24 => System.Windows.Media.PixelFormats.Bgr24,
            _ => System.Windows.Media.PixelFormats.Bgr32,
        };
        var bitmap = BitmapSource.Create(frame.Width, frame.Height, 96, 96, format, null, frame.Data, frame.Stride);
        bitmap.Freeze();
        return bitmap;
    }

    public IReadOnlyList<CalibrationRecord> GetCalibrationRecords() => _preferences.Calibrations.ToArray();

    public void SaveCalibrationRecords(IEnumerable<CalibrationRecord> records)
    {
        _preferences.Calibrations = records.ToList();
        _preferences.Save();
        NotifyCalibrationState();
    }

    public void DeselectSelectedMeasurement()
    {
        if (SelectedWorkspaceTab is not { } tab) return;
        tab.SelectedLineId = null;
        tab.SelectedCircleId = null;
        tab.SelectedEllipseId = null;
        tab.SelectedFreeContourId = null;
        tab.SelectedRectangleId = null;
        tab.SelectedPolylineId = null;
        tab.ScaleBarSelected = false;
    }

    [RelayCommand]
    private void ClearMeasurements()
    {
        if (SelectedWorkspaceTab is not { } tab) return;
        IsLineMeasurementMode = false;
        IsCircleMeasurementMode = false;
        IsEllipseMeasurementMode = false;
        IsFreeContourMeasurementMode = false;
        IsRectangleMeasurementMode = false;
        IsPolylineMeasurementMode = false;
        tab.LineMeasurements.Clear();
        tab.CircleMeasurements.Clear();
        tab.EllipseMeasurements.Clear();
        tab.FreeContourMeasurements.Clear();
        tab.RectangleMeasurements.Clear();
        tab.PolylineMeasurements.Clear();
        tab.SelectedLineId = null;
        tab.SelectedCircleId = null;
        tab.SelectedEllipseId = null;
        tab.SelectedFreeContourId = null;
        tab.SelectedRectangleId = null;
        tab.SelectedPolylineId = null;
    }

    public bool DeleteSelectedMeasurement()
    {
        var tab = SelectedWorkspaceTab;
        if (tab is null) return false;

        if (tab.SelectedCircleId is { } circleId)
        {
            var circle = tab.CircleMeasurements.FirstOrDefault(item => item.Id == circleId);
            tab.SelectedCircleId = null;
            if (circle is null) return false;
            tab.CircleMeasurements.Remove(circle);
            return true;
        }

        if (tab.SelectedEllipseId is { } ellipseId)
        {
            var ellipse = tab.EllipseMeasurements.FirstOrDefault(item => item.Id == ellipseId);
            tab.SelectedEllipseId = null;
            if (ellipse is null) return false;
            tab.EllipseMeasurements.Remove(ellipse);
            return true;
        }

        if (tab.SelectedFreeContourId is { } contourId)
        {
            var contour = tab.FreeContourMeasurements.FirstOrDefault(item => item.Id == contourId);
            tab.SelectedFreeContourId = null;
            if (contour is null) return false;
            tab.FreeContourMeasurements.Remove(contour);
            return true;
        }

        if (tab.SelectedRectangleId is { } rectangleId)
        {
            var rectangle = tab.RectangleMeasurements.FirstOrDefault(item => item.Id == rectangleId);
            tab.SelectedRectangleId = null;
            if (rectangle is null) return false;
            tab.RectangleMeasurements.Remove(rectangle);
            return true;
        }

        if (tab.SelectedPolylineId is { } polylineId)
        {
            var polyline = tab.PolylineMeasurements.FirstOrDefault(item => item.Id == polylineId);
            tab.SelectedPolylineId = null;
            if (polyline is null) return false;
            tab.PolylineMeasurements.Remove(polyline);
            return true;
        }

        if (tab.SelectedLineId is not { } lineId) return false;
        var line = tab.LineMeasurements.FirstOrDefault(item => item.Id == lineId);
        tab.SelectedLineId = null;
        if (line is null) return false;
        tab.LineMeasurements.Remove(line);
        return true;
    }

    public OpticalSystemSettingsDraft CreateOpticalSystemSettingsDraft() => new(
        Cameras.ToArray(), SelectedCamera, Objectives, _preferences.CMountMagnification, IsRecording);

    public void ApplyOpticalSystemSettings(OpticalSystemSettingsDraft draft)
    {
        if (draft.Objectives.Count == 0)
            throw new InvalidOperationException("Добавьте хотя бы один объектив.");
        if (draft.Objectives.Any(objective => objective.Magnification <= 0 ||
            (objective.NumericalAperture is { } na && (!double.IsFinite(na) || na <= 0)) ||
            (objective.WorkingDistanceMm is { } wd && (!double.IsFinite(wd) || wd <= 0))))
            throw new InvalidOperationException("Увеличение должно быть положительным; NA и WD должны быть положительными или пустыми.");
        if (draft.Objectives.Select(objective => objective.Magnification).Distinct().Count() != draft.Objectives.Count)
            throw new InvalidOperationException("Увеличения объективов должны быть уникальны.");
        if (draft.CMountMagnification is { } cMount &&
            (!double.IsFinite(cMount) || cMount < 0.30 || cMount > 2.50))
            throw new InvalidOperationException("Увеличение C-mount должно быть в диапазоне 0,30–2,50× или оставаться пустым.");
        if (IsRecording && draft.SelectedCamera is { } requestedCamera && !SameCamera(SelectedCamera, requestedCamera))
            throw new InvalidOperationException("Остановите запись перед сменой камеры.");
        if (draft.SelectedCamera is { } selected && !Cameras.Any(camera => SameCamera(camera, selected)))
            throw new InvalidOperationException("Выбранная камера больше не обнаружена. Обновите список камер.");

        int previouslySelectedMagnification = CurrentObjectiveMagnification;
        List<ObjectiveProfile> profiles = draft.Objectives
            .OrderBy(objective => objective.Magnification)
            .Select(objective => objective.Clone()).ToList();
        _preferences.Objectives = profiles.Select(objective => objective.Clone()).ToList();
        _preferences.CMountMagnification = draft.CMountMagnification;
        Objectives.Clear();
        foreach (ObjectiveProfile objective in profiles) Objectives.Add(objective);
        int restoredMagnification = profiles.Any(objective =>
            objective.Magnification == previouslySelectedMagnification)
            ? previouslySelectedMagnification
            : profiles[0].Magnification;
        CurrentObjectiveMagnification = restoredMagnification;
        OnPropertyChanged(nameof(CurrentObjectiveMagnification));
        _preferences.CurrentObjectiveMagnification = restoredMagnification;
        _preferences.Save();

        if (draft.SelectedCamera is { } camera && !SameCamera(SelectedCamera, camera))
            SelectedCamera = camera;
    }

    public string GetOpticalCameraDetails(CameraInfo? camera)
    {
        if (camera is null) return "Камера не выбрана.";
        var lines = new List<string>
        {
            $"Название: {camera.Name}",
            $"Тип: {(camera.IsMono ? "монохромная" : "цветная")}",
            $"ID устройства: {camera.Id}",
            $"Доступные разрешения: {(camera.Resolutions.Count == 0 ? "нет данных" : string.Join("; ", camera.Resolutions))}",
        };
        if (_session.Camera is { } active && SameCamera(active.Info, camera))
        {
            if (active.Controls is { } controls)
            {
                var exposure = controls.ExposureTimeRange;
                var gain = controls.GainRange;
                lines.Add($"Экспозиция: {controls.ExposureTimeUs} мкс (диапазон {exposure.Min}–{exposure.Max} мкс)");
                lines.Add(gain is { } range
                    ? $"Усиление: {controls.Gain} (диапазон {range.Min}–{range.Max})"
                    : "Усиление: камера не сообщает поддержку");
            }
            else
            {
                lines.Add("Экспозиция и усиление: камера не сообщает поддержку");
            }
            using var frameLease = active.AcquireLatestFrame();
            lines.Add(frameLease is { } lease
                ? $"Формат потока: {lease.Frame.Format}, 8 бит на канал (разрядность сенсора отдельно не сообщается)"
                : "Разрядность: ожидается первый кадр");
        }
        else
        {
            lines.Add("Экспозиция и усиление: откройте выбранную камеру для чтения параметров");
            lines.Add("Разрядность сенсора: не предоставлена драйвером");
        }
        return string.Join(Environment.NewLine, lines);
    }

    public CameraSettingsDraft CreateCameraSettingsDraft()
    {
        return new CameraSettingsDraft(
            Cameras.ToArray(),
            SelectedCamera,
            IsOpen,
            IsRecording,
            SelectedResolution ?? _preferences.VideoResolution,
            _preferences.PhotoResolution,
            _preferences.AutoExposureOnStartup);
    }

    public void ApplyCameraSettings(CameraSettingsDraft draft)
    {
        if (IsRecording && (!SameCamera(SelectedCamera, draft.SelectedCamera) ||
            draft.VideoResolution != _session.Camera?.CurrentResolution))
            throw new InvalidOperationException("Остановите запись перед сменой камеры или разрешения видео.");
        if (draft.SelectedCamera is { } selected)
        {
            if (draft.VideoResolution is not { } video || draft.PhotoResolution is not { } photo ||
                !selected.Resolutions.Contains(video) || !selected.Resolutions.Contains(photo))
                throw new InvalidOperationException("Выберите поддерживаемые разрешения для видео и фото.");
        }

        _preferences.AutoExposureOnStartup = draft.AutoExposureOnStartup;
        if (draft.SelectedCamera is { } selectedCamera)
        {
            _preferences.CameraProvider = selectedCamera.Provider;
            _preferences.CameraId = selectedCamera.Id;
        }
        if (draft.VideoResolution is { } preferredVideo)
            _preferences.VideoResolution = preferredVideo;
        if (draft.PhotoResolution is { } preferredPhoto)
            _preferences.PhotoResolution = preferredPhoto;
        _session.Settings.VideoResolution = draft.VideoResolution;
        _session.Settings.PhotoResolution = draft.PhotoResolution;
        _preferences.Save();

        if (draft.SelectedCamera is { } camera && !SameCamera(SelectedCamera, camera))
            SelectedCamera = camera;
        else if (draft.SelectedCamera is { } currentCamera)
            ApplyCameraResolutionPreferences(currentCamera, draft.VideoResolution, draft.PhotoResolution);

        if (_session.Camera?.Controls is { } controls)
        {
            controls.AutoExposure = draft.AutoExposureOnStartup;
            LoadControls();
        }
    }

    private void ApplyCameraResolutionPreferences(CameraInfo camera, Resolution? video, Resolution? photo)
    {
        if (_session.Camera is { } openCamera && SameCamera(openCamera.Info, camera))
        {
            if (video is { } selectedVideo && selectedVideo != openCamera.CurrentResolution)
            {
                _session.ChangeResolution(selectedVideo);
                _syncing = true;
                SelectedResolution = selectedVideo;
                _syncing = false;
            }
        }
        _session.Settings.VideoResolution = video;
        _session.Settings.PhotoResolution = photo;
    }

    private static bool SameCamera(CameraInfo? left, CameraInfo? right) =>
        left is not null && right is not null && left.Provider == right.Provider && left.Id == right.Id;

    public MeasurementSettingsDraft CreateMeasurementSettingsDraft() => new(
        _preferences.MeasurementSignificantDigits,
        _preferences.MeasurementLineColorHex,
        _preferences.ScaleBarLengthMicrometers,
        _preferences.MeasurementResultFileFormat);

    public void ApplyMeasurementSettings(MeasurementSettingsDraft draft)
    {
        if (draft.SignificantDigits is < 2 or > 4)
            throw new InvalidOperationException("Число значащих цифр должно быть от 2 до 4.");
        if (!draft.TryGetScaleLength(out double scaleLength))
            throw new InvalidOperationException("Длина масштабной линейки должна быть от 0,01 до 1 000 000 мкм.");
        if (draft.SelectedLineColor is null || !Enum.IsDefined(draft.ResultFormat))
            throw new InvalidOperationException("Выберите цвет линий и формат результата.");

        _preferences.MeasurementSignificantDigits = draft.SignificantDigits;
        _preferences.MeasurementLineColorHex = draft.SelectedLineColor.Hex;
        _preferences.ScaleBarLengthMicrometers = scaleLength;
        _preferences.MeasurementResultFileFormat = draft.ResultFormat;
        _preferences.Save();
        OnPropertyChanged(nameof(MeasurementSignificantDigits));
        OnPropertyChanged(nameof(MeasurementLineColor));
        OnPropertyChanged(nameof(ScaleBarLengthMicrometers));
        RefreshMeasurementResultRows();
    }

    private static Color ParseColorHex(string hex)
    {
        string digits = hex.TrimStart('#');
        if (digits.Length == 6)
            return Color.FromRgb(
                Convert.ToByte(digits[..2], 16), Convert.ToByte(digits[2..4], 16), Convert.ToByte(digits[4..6], 16));
        if (digits.Length == 8)
            return Color.FromArgb(
                Convert.ToByte(digits[..2], 16), Convert.ToByte(digits[2..4], 16),
                Convert.ToByte(digits[4..6], 16), Convert.ToByte(digits[6..8], 16));
        return Colors.Yellow;
    }

    public FilesSettingsDraft CreateFilesSettingsDraft() => new(
        _preferences.SessionDirectory,
        _preferences.SnapshotPrefix,
        _preferences.WorkingDirectory,
        _preferences.SnapshotFormat);

    public void ApplyFilesSettings(FilesSettingsDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.SessionDirectory) || string.IsNullOrWhiteSpace(draft.WorkingDirectory))
            throw new InvalidOperationException("Укажите папки для снимков и для работы с файлами.");
        string sessionDirectory = Path.GetFullPath(draft.SessionDirectory.Trim());
        string workingDirectory = Path.GetFullPath(draft.WorkingDirectory.Trim());
        string prefix = draft.SnapshotPrefix.Trim();
        if (string.IsNullOrWhiteSpace(prefix) || prefix.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidOperationException("Укажите префикс имени файла без недопустимых символов.");
        if (!Enum.IsDefined(draft.SnapshotFormat))
            throw new InvalidOperationException("Выбран неизвестный формат сохранения.");

        _preferences.SessionDirectory = sessionDirectory;
        _preferences.WorkingDirectory = workingDirectory;
        _preferences.SnapshotPrefix = prefix;
        _preferences.SnapshotFormat = draft.SnapshotFormat;
        _session.Settings.SnapshotDirectory = sessionDirectory;
        _session.Settings.SnapshotPrefix = prefix;
        _preferences.Save();
    }

    public string WorkingDirectory => _preferences.WorkingDirectory;
    public string SnapshotPrefix => _preferences.SnapshotPrefix;
    public ImageFileFormat SnapshotFormat => _preferences.SnapshotFormat;
    public string SnapshotExtension => SnapshotFormat switch
    {
        ImageFileFormat.Jpeg => ".jpg",
        ImageFileFormat.Bmp => ".bmp",
        ImageFileFormat.Tiff => ".tiff",
        _ => ".png",
    };
    public int SnapshotFormatFilterIndex => (int)SnapshotFormat + 1;

    private void ApplySettings()
    {
        var s = _session.Settings;
        s.Codec = SelectedCodec.Codec;
        s.OutputDirectory = OutputDirectory;
        s.RecordFps = double.TryParse(FpsText.Replace(',', '.'), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var f) && f > 0 ? f : 0;
    }

    private void Tick()
    {
        var cam = _session.Camera;
        if (cam is null) return;
        var r = cam.CurrentResolution;
        FrameInfo = $"{r?.Width}x{r?.Height}   {cam.MeasuredFps:0.0} к/с   кадров: {cam.TotalFrames}";
        NotifyCalibrationState();
        if (_session.Recorder is { } rec)
        {
            RecordInfo = rec.Error is { } err
                ? "Ошибка записи: " + err
                : $"REC {rec.Duration:hh\\:mm\\:ss}   кадров {rec.Frames}, повторов {rec.RepeatedFrames}";
        }
    }

    private void OnCameraFaulted(object? sender, CameraFault fault)
    {
        App.Current.Dispatcher.BeginInvoke(() =>
        {
            if (fault.Kind == CameraFaultKind.NoFrameTimeout)
            {
                Status = "Нет кадров от камеры: " + fault.Message;
                return;
            }
            Close();
            Warning = "Сбой камеры: " + fault.Message + ". Запись остановлена.";
            RefreshCameras();
        });
    }

    public void Dispose()
    {
        _timer.Stop();
        if (_resultsTab is not null)
            _resultsTab.Measurements.CollectionChanged -= OnMeasurementResultsCollectionChanged;
        Presenter.Dispose();
        _session.Dispose();
    }
}
