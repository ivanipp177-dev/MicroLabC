// Тестовое консольное приложение модуля записи.
// dotnet run --project samples/Recording.TestApp -- [--sim] [--seconds 5] [--codec H264|Mjpeg|Ffv1] [--out папка]
using MicroLab.Camera.Simulated;
using MicroLab.Camera.ToupTek;
using MicroLab.Capture;
using MicroLab.Core;
using MicroLab.Recording;

bool sim = args.Contains("--sim");
double seconds = double.Parse(Arg("--seconds") ?? "5", System.Globalization.CultureInfo.InvariantCulture);
var settings = new CaptureSettings();
if (Arg("--codec") is { } codec) settings.Codec = Enum.Parse<VideoCodec>(codec, ignoreCase: true);
if (Arg("--out") is { } outDir) settings.OutputDirectory = Path.GetFullPath(outDir);

Console.WriteLine($"ffmpeg: {Ffmpeg.Path ?? "НЕ НАЙДЕН (winget install Gyan.FFmpeg)"}");
ICameraProvider[] providers = sim ? [new SimulatedCameraProvider()] : [new ToupTekCameraProvider()];
using var session = new CaptureSession(providers, settings);

var cameras = session.FindCameras();
if (cameras.Count == 0) { Console.WriteLine("Камеры не найдены."); return 1; }
foreach (var c in cameras) Console.WriteLine($"  {c.Provider}: {c.Name} [{string.Join(", ", c.Resolutions)}]");

var cam = session.Open(cameras[0]);
session.CameraFaulted += (_, f) => Console.WriteLine($"Сбой камеры: {f.Kind} {f.Message}");
Console.WriteLine($"Открыта {cam.Info.Name}, разрешение {cam.CurrentResolution}" +
                  (session.MinResolutionSupported ? "" : " (1920x1080 не поддерживается)"));

var sw = System.Diagnostics.Stopwatch.StartNew();
bool hasFrame = false;
while (!hasFrame && sw.Elapsed < TimeSpan.FromSeconds(10))
{
    using var lease = cam.AcquireLatestFrame();
    hasFrame = lease is not null;
    if (!hasFrame) Thread.Sleep(20);
}
if (!hasFrame) { Console.WriteLine("Нет кадров за 10 с."); return 2; }
Thread.Sleep(1000); // даём измерить частоту
Console.WriteLine($"Частота камеры: {cam.MeasuredFps:0.0} к/с, запись с {session.EffectiveRecordFps():0.##} к/с");

Console.WriteLine("Снимок: " + session.Snapshot());
if (!Ffmpeg.IsAvailable) return 3;

var rec = session.StartRecording();
Console.WriteLine($"Запись {seconds} с в {rec.Options.Path} ...");
Thread.Sleep(TimeSpan.FromSeconds(seconds));
var result = session.StopRecording();
Console.WriteLine($"Готово: {result.Path}");
Console.WriteLine($"  длительность {result.Duration.TotalSeconds:0.00} с, кадров {result.Frames}, повторов {result.RepeatedFrames}, " +
                  $"размер {new FileInfo(result.Path).Length / 1024} КБ");
return 0;

string? Arg(string name)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}
