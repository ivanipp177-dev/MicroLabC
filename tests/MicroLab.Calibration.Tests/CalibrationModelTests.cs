using MicroLab.Calibration;

namespace MicroLab.Calibration.Tests;

public sealed class CalibrationModelTests
{
    [Fact]
    public void KeyEqualityIncludesCameraObjectiveAdapterAndBothResolutionDimensions()
    {
        var key = new CalibrationKey("cam-01", 20, 0.50, 1920, 1080);

        Assert.Equal(key, new CalibrationKey("cam-01", 20, 0.50, 1920, 1080));
        Assert.NotEqual(key, new CalibrationKey("cam-02", 20, 0.50, 1920, 1080));
        Assert.NotEqual(key, new CalibrationKey("cam-01", 40, 0.50, 1920, 1080));
        Assert.NotEqual(key, new CalibrationKey("cam-01", 20, 0.70, 1920, 1080));
        Assert.NotEqual(key, new CalibrationKey("cam-01", 20, 0.50, 1280, 1080));
        Assert.NotEqual(key, new CalibrationKey("cam-01", 20, 0.50, 1920, 720));
        Assert.NotEqual(key, new CalibrationKey("cam-01", 20, null, 1920, 1080));
    }

    [Fact]
    public void KeyTrimsDeviceIdAndAllowsOptionalAdapter()
    {
        var key = new CalibrationKey("  camera-42  ", 10, null, 640, 480);

        Assert.Equal("camera-42", key.CameraId);
        Assert.Null(key.CMountMagnification);
    }

    [Theory]
    [InlineData(0.29)]
    [InlineData(2.51)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void KeyRejectsAdapterMagnificationOutsideSupportedRange(double magnification)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CalibrationKey("camera", 10, magnification, 640, 480));
    }

    [Fact]
    public void KeyRejectsMissingIdentityAndInvalidObjectiveOrResolution()
    {
        Assert.Throws<ArgumentException>(() => new CalibrationKey(" ", 10, null, 640, 480));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CalibrationKey("camera", 0, null, 640, 480));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CalibrationKey("camera", 10, null, 0, 480));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CalibrationKey("camera", 10, null, 640, 0));
    }

    [Fact]
    public void RecordStoresIndependentPositiveXAndYScales()
    {
        var key = new CalibrationKey("camera", 40, 0.75, 2048, 1536);
        var calibratedAt = DateTimeOffset.Parse("2026-12-09T12:00:00Z");
        var record = new CalibrationRecord(key, 0.125, 0.126, calibratedAt);

        Assert.Equal(key, record.Key);
        Assert.Equal(0.125, record.MicrometersPerPixelX);
        Assert.Equal(0.126, record.MicrometersPerPixelY);
        Assert.Equal(calibratedAt, record.CalibratedAt);
    }

    [Theory]
    [InlineData(0, 0.1)]
    [InlineData(-0.1, 0.1)]
    [InlineData(double.NaN, 0.1)]
    [InlineData(double.PositiveInfinity, 0.1)]
    [InlineData(0.1, 0)]
    public void RecordRejectsNonPositiveOrNonFiniteScale(double x, double y)
    {
        var key = new CalibrationKey("camera", 10, null, 640, 480);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CalibrationRecord(key, x, y, DateTimeOffset.UtcNow));
    }
}
