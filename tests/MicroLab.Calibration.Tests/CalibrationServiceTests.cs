using MicroLab.Calibration;

namespace MicroLab.Calibration.Tests;

public sealed class CalibrationServiceTests
{
    private static readonly CalibrationResolution Hd = new(1920, 1080);
    private static readonly CalibrationResolution FullHd = new(3840, 2160);

    private static OpticalSystemContext CreateContext(CalibrationResolution? extraSupported = null) =>
        new("camera-1", 20, 0.50,
            extraSupported is { } extra ? new[] { Hd, extra } : new[] { Hd });

    private static CalibrationRecord CreateRecord(CalibrationResolution resolution,
        string cameraId = "camera-1", int objective = 20, double? adapter = 0.50,
        double x = 0.125, double y = 0.126, DateTimeOffset? calibratedAt = null) =>
        new(new CalibrationKey(cameraId, objective, adapter, resolution.Width, resolution.Height),
            x, y, calibratedAt ?? DateTimeOffset.UtcNow);

    [Fact]
    public void GetsSeparateScalesForExactCurrentOpticalSystemAndSupportedResolution()
    {
        var record = CreateRecord(Hd, x: 0.125, y: 0.126);
        ICalibrationService service = new CalibrationService([record]);

        CalibrationScale? scale = service.GetScaleForCurrentMode(CreateContext(), Hd);

        Assert.NotNull(scale);
        Assert.Equal(0.125, scale.MicrometersPerPixelX);
        Assert.Equal(0.126, scale.MicrometersPerPixelY);
        Assert.True(service.IsCalibrationValid(CreateContext(), Hd));
        Assert.Equal(CalibrationValidityStatus.Valid, service.Validate(CreateContext(), Hd).Status);
    }

    [Fact]
    public void DoesNotApproximateOrReuseCalibrationFromAnotherResolution()
    {
        var service = new CalibrationService([CreateRecord(Hd)]);
        var context = CreateContext(extraSupported: FullHd);

        Assert.Null(service.GetScaleForCurrentMode(context, FullHd));
        Assert.False(service.IsCalibrationValid(context, FullHd));
        Assert.Equal(CalibrationValidityStatus.MissingCalibration, service.Validate(context, FullHd).Status);
    }

    [Fact]
    public void RejectsResolutionNotSupportedByCameraEvenIfRecordExists()
    {
        var service = new CalibrationService([CreateRecord(FullHd)]);

        Assert.Null(service.GetScaleForCurrentMode(CreateContext(), FullHd));
        Assert.False(service.IsCalibrationValid(CreateContext(), FullHd));
        Assert.Equal(CalibrationValidityStatus.UnsupportedResolution,
            service.Validate(CreateContext(), FullHd).Status);
    }

    [Theory]
    [InlineData("camera-2", 20, 0.50)]
    [InlineData("camera-1", 40, 0.50)]
    [InlineData("camera-1", 20, 0.75)]
    [InlineData("camera-1", 20, null)]
    public void RejectsCalibrationFromDifferentKey(string cameraId, int objective, double? adapter)
    {
        var service = new CalibrationService([CreateRecord(Hd)]);
        var context = new OpticalSystemContext(cameraId, objective, adapter, [Hd]);

        Assert.False(service.IsCalibrationValid(context, Hd));
        Assert.Null(service.GetScaleForCurrentMode(context, Hd));
    }

    [Fact]
    public void UsesMostRecentlyCalibratedRecordWhenDuplicateKeysExist()
    {
        DateTimeOffset older = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        DateTimeOffset newer = DateTimeOffset.Parse("2026-02-01T00:00:00Z");
        var service = new CalibrationService([
            CreateRecord(Hd, x: 0.1, y: 0.1, calibratedAt: older),
            CreateRecord(Hd, x: 0.2, y: 0.2, calibratedAt: newer),
        ]);

        CalibrationScale? scale = service.GetScaleForCurrentMode(CreateContext(), Hd);

        Assert.NotNull(scale);
        Assert.Equal(0.2, scale.MicrometersPerPixelX);
        Assert.Equal(0.2, scale.MicrometersPerPixelY);
    }
}
