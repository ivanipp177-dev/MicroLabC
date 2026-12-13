using System.Text.Json;
using MicroLab.Measurement;

namespace MicroLab.Imaging;

/// <summary>Читает и записывает JSON sidecar рядом с файлом снимка.</summary>
public static class ImageSidecarStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    /// <summary>Используется суффикс .json после исходного расширения, например sample.tif.json.</summary>
    public static string GetSidecarPath(string imagePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(imagePath);
        return Path.GetFullPath(imagePath) + ".json";
    }

    public static void Save(string imagePath, ImageDocumentMetadata metadata)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(imagePath);
        ArgumentNullException.ThrowIfNull(metadata);
        if (metadata.ImageWidth <= 0 || metadata.ImageHeight <= 0)
            throw new ArgumentException("Для записи sidecar требуются размеры исходного изображения.", nameof(metadata));

        var payload = ToPayload(metadata);
        string sidecarPath = GetSidecarPath(imagePath);
        string directory = Path.GetDirectoryName(sidecarPath)!;
        Directory.CreateDirectory(directory);
        string temporaryPath = sidecarPath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            string json = JsonSerializer.Serialize(payload, JsonOptions);
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, sidecarPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    /// <summary>Возвращает null, если у снимка пока нет sidecar. Версия 1 мигрируется из нормализованных координат.</summary>
    public static ImageDocumentMetadata? Load(string imagePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(imagePath);
        string sidecarPath = GetSidecarPath(imagePath);
        if (!File.Exists(sidecarPath)) return null;

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(sidecarPath));
        if (!document.RootElement.TryGetProperty("schemaVersion", out JsonElement versionElement) ||
            !versionElement.TryGetInt32(out int version))
            throw new InvalidDataException($"В sidecar отсутствует версия схемы: {sidecarPath}");

        return version switch
        {
            1 => FromLegacyPayload(JsonSerializer.Deserialize<LegacySidecarPayload>(
                document.RootElement.GetRawText(), JsonOptions)
                ?? throw new InvalidDataException($"Файл метаданных пуст или повреждён: {sidecarPath}")),
            ImageDocumentMetadata.CurrentSchemaVersion => FromPayload(JsonSerializer.Deserialize<SidecarPayload>(
                document.RootElement.GetRawText(), JsonOptions)
                ?? throw new InvalidDataException($"Файл метаданных пуст или повреждён: {sidecarPath}")),
            _ => throw new InvalidDataException(
                $"Версия метаданных {version} не поддерживается (ожидается 1 или {ImageDocumentMetadata.CurrentSchemaVersion})."),
        };
    }

    private static SidecarPayload ToPayload(ImageDocumentMetadata metadata)
    {
        var payload = new SidecarPayload
        {
            SavedAt = metadata.SavedAt,
            ImageFileName = metadata.ImageFileName,
            GraphicsFlattened = metadata.GraphicsFlattened,
            OriginalImageFileName = metadata.OriginalImageFileName,
            ImageWidth = metadata.ImageWidth,
            ImageHeight = metadata.ImageHeight,
            ObjectiveMagnification = metadata.ObjectiveMagnification,
            MicrometersPerPixel = metadata.MicrometersPerPixel,
            Camera = metadata.Camera,
            Measurements = (metadata.Measurements ?? [])
                .Select(figure => ImageCoordinateMapper.ToPixels(figure, metadata.ImageWidth, metadata.ImageHeight))
                .ToList(),
            ScaleBar = metadata.ScaleBar is { } scaleBar
                ? new PixelScaleBarSnapshot(
                    scaleBar.Visible,
                    scaleBar.X is { } x ? x * metadata.ImageWidth : null,
                    scaleBar.Y is { } y ? y * metadata.ImageHeight : null,
                    scaleBar.LengthMicrometers)
                : null,
        };
        return payload;
    }

    private static ImageDocumentMetadata FromPayload(SidecarPayload payload)
    {
        if (payload.ImageWidth <= 0 || payload.ImageHeight <= 0)
            throw new InvalidDataException("В sidecar версии 2 должны быть указаны положительные размеры изображения.");
        return new ImageDocumentMetadata
        {
            SchemaVersion = ImageDocumentMetadata.CurrentSchemaVersion,
            SavedAt = payload.SavedAt,
            ImageFileName = payload.ImageFileName,
            GraphicsFlattened = payload.GraphicsFlattened,
            OriginalImageFileName = payload.OriginalImageFileName,
            ImageWidth = payload.ImageWidth,
            ImageHeight = payload.ImageHeight,
            ObjectiveMagnification = payload.ObjectiveMagnification,
            MicrometersPerPixel = payload.MicrometersPerPixel,
            Camera = payload.Camera,
            Measurements = (payload.Measurements ?? [])
                .Select(figure => ImageCoordinateMapper.ToNormalized(figure, payload.ImageWidth, payload.ImageHeight))
                .ToList(),
            ScaleBar = payload.ScaleBar is { } scaleBar
                ? new ScaleBarSnapshot(
                    scaleBar.Visible,
                    scaleBar.PixelX is { } x ? x / payload.ImageWidth : null,
                    scaleBar.PixelY is { } y ? y / payload.ImageHeight : null,
                    scaleBar.LengthMicrometers)
                : null,
        };
    }

    private static ImageDocumentMetadata FromLegacyPayload(LegacySidecarPayload payload) => new()
    {
        SchemaVersion = ImageDocumentMetadata.CurrentSchemaVersion,
        SavedAt = payload.SavedAt,
        ImageFileName = payload.ImageFileName,
        GraphicsFlattened = payload.GraphicsFlattened,
        OriginalImageFileName = payload.OriginalImageFileName,
        ImageWidth = payload.ImageWidth,
        ImageHeight = payload.ImageHeight,
        ObjectiveMagnification = payload.ObjectiveMagnification,
        MicrometersPerPixel = payload.MicrometersPerPixel,
        Camera = payload.Camera,
        Measurements = payload.Measurements ?? [],
        ScaleBar = payload.ScaleBar,
    };

    private sealed class SidecarPayload
    {
        public SidecarPayload() { }

        public int SchemaVersion { get; set; } = ImageDocumentMetadata.CurrentSchemaVersion;
        public DateTimeOffset SavedAt { get; set; } = DateTimeOffset.Now;
        public string ImageFileName { get; set; } = string.Empty;
        public bool GraphicsFlattened { get; set; }
        public string? OriginalImageFileName { get; set; }
        public int ImageWidth { get; set; }
        public int ImageHeight { get; set; }
        public int ObjectiveMagnification { get; set; }
        public double? MicrometersPerPixel { get; set; }
        public CameraSettingsSnapshot? Camera { get; set; }
        public List<PixelMeasurementFigure> Measurements { get; set; } = [];
        public PixelScaleBarSnapshot? ScaleBar { get; set; }
    }

    private sealed class LegacySidecarPayload
    {
        public LegacySidecarPayload() { }

        public int SchemaVersion { get; set; } = 1;
        public DateTimeOffset SavedAt { get; set; }
        public string ImageFileName { get; set; } = string.Empty;
        public bool GraphicsFlattened { get; set; }
        public string? OriginalImageFileName { get; set; }
        public int ImageWidth { get; set; }
        public int ImageHeight { get; set; }
        public int ObjectiveMagnification { get; set; }
        public double? MicrometersPerPixel { get; set; }
        public CameraSettingsSnapshot? Camera { get; set; }
        public List<IMeasurementFigure>? Measurements { get; set; } = [];
        public ScaleBarSnapshot? ScaleBar { get; set; }
    }

}
