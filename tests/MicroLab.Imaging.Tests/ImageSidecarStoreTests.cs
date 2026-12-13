using MicroLab.Core;
using MicroLab.Imaging;
using MicroLab.Measurement;

namespace MicroLab.Imaging.Tests;

public sealed class ImageSidecarStoreTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsImageMetadataAndEveryFigureKind()
    {
        string directory = Path.Combine(Path.GetTempPath(), "MicroLab.Imaging.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string imagePath = Path.Combine(directory, "sample.tif");
        var figures = new List<IMeasurementFigure>
        {
            new LineMeasurement(Guid.NewGuid(), 0.1, 0.2, 0.8, 0.9, 12.3),
            new CircleMeasurement(Guid.NewGuid(), 0.5, 0.5, 0.2, 25),
            new EllipseMeasurement(Guid.NewGuid(), 0.4, 0.6, 0.2, 0.1, 0.3, 20, 10),
            new FreeContourMeasurement(Guid.NewGuid(), [new(0.1, 0.1), new(0.8, 0.1), new(0.5, 0.7)], 123),
            new RectangleMeasurement(Guid.NewGuid(), 0.5, 0.5, 0.2, 0.1, 0.4, 40, 20),
            new PolylineMeasurement(Guid.NewGuid(), [new(0.1, 0.2), new(0.5, 0.8)], 15),
        };
        var metadata = new ImageDocumentMetadata
        {
            ImageFileName = Path.GetFileName(imagePath),
            GraphicsFlattened = true,
            OriginalImageFileName = "sample.original.tif",
            ImageWidth = 1000,
            ImageHeight = 500,
            ObjectiveMagnification = 10,
            MicrometersPerPixel = 0.125,
            Camera = new CameraSettingsSnapshot("sim", "device-7", "Test camera", 1920, 1080,
                PixelFormat.Bgr32, DateTimeOffset.Parse("2026-12-12T10:11:12Z"), true, 2.5, 110),
            Measurements = figures,
            ScaleBar = new ScaleBarSnapshot(true, 0.72, 0.83, 10),
        };

        try
        {
            ImageSidecarStore.Save(imagePath, metadata);
            var restored = ImageSidecarStore.Load(imagePath);

            Assert.NotNull(restored);
            Assert.Equal(Path.GetFullPath(imagePath) + ".json", ImageSidecarStore.GetSidecarPath(imagePath));
            Assert.Equal("sample.tif", restored.ImageFileName);
            Assert.Equal(1000, restored.ImageWidth);
            Assert.Equal(500, restored.ImageHeight);
            Assert.True(restored.GraphicsFlattened);
            Assert.Equal("sample.original.tif", restored.OriginalImageFileName);
            Assert.Equal(10, restored.ObjectiveMagnification);
            Assert.Equal(0.125, restored.MicrometersPerPixel);
            Assert.Equal(6, restored.Measurements.Count);
            Assert.Equal(figures.Select(item => item.GetType()), restored.Measurements.Select(item => item.GetType()));
            var restoredLine = Assert.IsType<LineMeasurement>(restored.Measurements[0]);
            Assert.Equal(0.1, restoredLine.StartX);
            Assert.Equal(0.2, restoredLine.StartY);
            Assert.Equal(0.2, Assert.IsType<CircleMeasurement>(restored.Measurements[1]).RadiusFraction);
            Assert.Equal(0.2, Assert.IsType<EllipseMeasurement>(restored.Measurements[2]).SemiAxis1Fraction);
            Assert.Equal(new MeasurementPoint(0.1, 0.1), Assert.IsType<FreeContourMeasurement>(restored.Measurements[3]).Vertices[0]);
            Assert.Equal(0.2, Assert.IsType<RectangleMeasurement>(restored.Measurements[4]).HalfWidthFraction);
            Assert.Equal(new MeasurementPoint(0.1, 0.2), Assert.IsType<PolylineMeasurement>(restored.Measurements[5]).Vertices[0]);
            using var json = System.Text.Json.JsonDocument.Parse(
                File.ReadAllText(ImageSidecarStore.GetSidecarPath(imagePath)));
            var serializedLine = json.RootElement.GetProperty("measurements")[0];
            Assert.Equal(100, serializedLine.GetProperty("startX").GetDouble());
            Assert.Equal(100, serializedLine.GetProperty("startY").GetDouble());
            Assert.Equal("line", serializedLine.GetProperty("kind").GetString());
            var serializedScaleBar = json.RootElement.GetProperty("scaleBar");
            Assert.Equal(720, serializedScaleBar.GetProperty("pixelX").GetDouble());
            Assert.Equal(415, serializedScaleBar.GetProperty("pixelY").GetDouble());
            Assert.Equal("device-7", restored.Camera?.DeviceId);
            Assert.Equal(1920, restored.Camera?.Width);
            Assert.Equal(0.72, restored.ScaleBar?.X);
            Assert.Equal(10, restored.ScaleBar?.LengthMicrometers);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Load_MigratesLegacyNormalizedFiguresWhenSavedAgain()
    {
        string directory = Path.Combine(Path.GetTempPath(), "MicroLab.Imaging.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string imagePath = Path.Combine(directory, "legacy.png");
        string sidecarPath = ImageSidecarStore.GetSidecarPath(imagePath);
        string id = Guid.NewGuid().ToString();
        File.WriteAllText(sidecarPath, $$"""
            {
              "schemaVersion": 1,
              "imageFileName": "legacy.png",
              "objectiveMagnification": 4,
              "measurements": [
                { "kind": "line", "id": "{{id}}", "startX": 0.25, "startY": 0.5, "endX": 0.75, "endY": 0.5, "distanceMicrometers": 10 }
              ]
            }
            """);

        try
        {
            var metadata = ImageSidecarStore.Load(imagePath);
            Assert.NotNull(metadata);
            Assert.Equal(0.25, Assert.IsType<LineMeasurement>(metadata.Measurements[0]).StartX);
            metadata.ImageWidth = 800;
            metadata.ImageHeight = 600;
            ImageSidecarStore.Save(imagePath, metadata);

            using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(sidecarPath));
            Assert.Equal(ImageDocumentMetadata.CurrentSchemaVersion,
                json.RootElement.GetProperty("schemaVersion").GetInt32());
            Assert.Equal(200, json.RootElement.GetProperty("measurements")[0].GetProperty("startX").GetDouble());
            var migrated = ImageSidecarStore.Load(imagePath);
            Assert.Equal(0.25, Assert.IsType<LineMeasurement>(migrated!.Measurements[0]).StartX);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Load_ReturnsNullWhenNoSidecarExists()
    {
        string imagePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".png");
        Assert.Null(ImageSidecarStore.Load(imagePath));
    }

    [Fact]
    public void FrameBufferLease_ProvidesRequestedSpanAndCanBeDisposedTwice()
    {
        using var lease = FrameBufferPool.Shared.Rent(1024);
        Assert.Equal(1024, lease.Memory.Length);
        lease.Span[0] = 42;
        Assert.Equal(42, lease.Buffer[0]);
        lease.Dispose();
        lease.Dispose();
        Assert.Throws<ObjectDisposedException>(() => _ = lease.Buffer);
    }
}
