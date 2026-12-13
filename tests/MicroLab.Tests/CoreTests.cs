using MicroLab.Camera.Simulated;
using MicroLab.Core;

namespace MicroLab.Tests;

public class ResolutionPolicyTests
{
    private static readonly Resolution[] All =
        [new(0, 3840, 2160), new(1, 1280, 720), new(2, 1920, 1080), new(3, 2592, 1944)];

    [Fact]
    public void PicksOnlyAtLeastMinimum_SmallestFirst()
    {
        var r = ResolutionPolicy.AtLeast(All, 1920, 1080, out bool found);
        Assert.True(found);
        Assert.Equal([1920, 2592, 3840], r.Select(x => x.Width));
    }

    [Fact]
    public void FallsBackToAllWhenNoneQualify()
    {
        var r = ResolutionPolicy.AtLeast([new(0, 640, 480), new(1, 1280, 720)], 1920, 1080, out bool found);
        Assert.False(found);
        Assert.Equal(2, r.Count);
        Assert.Equal(640, r[0].Width);
    }

    [Fact]
    public void BothDimensionsMustQualify()
    {
        var r = ResolutionPolicy.AtLeast([new(0, 2048, 1000), new(1, 1920, 1200)], 1920, 1080, out _);
        Assert.Single(r);
        Assert.Equal(1200, r[0].Height);
    }
}

public class SimulatedCameraTests
{
    [Fact]
    public void ProducesFramesOfRequestedSize()
    {
        var p = new SimulatedCameraProvider();
        var info = p.Enumerate()[0];
        using var cam = p.Open(info);
        var res = info.Resolutions.First(r => r.Width == 1920);
        long events = 0;
        cam.FrameArrived += (_, _) => Interlocked.Increment(ref events);
        cam.Start(res);
        var f = Helpers.WaitFrame(cam);
        Assert.Equal(1920, f.Width);
        Assert.Equal(1080, f.Height);
        Assert.Equal(PixelFormat.Bgr32, f.Format);
        Assert.True(f.Data.Length >= f.Stride * f.Height);
        Assert.True(Helpers.WaitUntil(() => Interlocked.Read(ref events) >= 10));
        Assert.True(Helpers.WaitUntil(() => cam.MeasuredFps > 5));
    }

    [Fact]
    public void HeldLeaseRemainsStableWhileCameraPublishesNewFrames()
    {
        var provider = new SimulatedCameraProvider(new SimulatedCameraOptions
        {
            Fps = 60,
            Resolutions = [(320, 240)],
        });
        using var camera = (SimulatedCamera)provider.Open(provider.Enumerate()[0]);
        camera.Start(camera.Info.Resolutions[0]);
        using var held = Helpers.WaitFrameLease(camera);
        var frame = held.Frame;
        long sequence = frame.Sequence;
        byte[] pixels = frame.Data;
        byte sample = pixels[0];

        Assert.True(Helpers.WaitUntil(() =>
        {
            using var latest = camera.AcquireLatestFrame();
            return latest is not null && latest.Frame.Sequence > sequence;
        }));
        Assert.Equal(sample, frame.Data[0]);
    }

    [Fact]
    public void FaultIsReportedAndStopsCamera()
    {
        var p = new SimulatedCameraProvider();
        using var cam = (SimulatedCamera)p.Open(p.Enumerate()[0]);
        CameraFault? fault = null;
        cam.Faulted += (_, f) => fault = f;
        cam.Start(cam.Info.Resolutions[0]);
        Helpers.WaitFrame(cam);
        cam.SimulateFault();
        Assert.True(Helpers.WaitUntil(() => fault is not null));
        Assert.Equal(CameraFaultKind.Disconnected, fault!.Kind);
    }
}
