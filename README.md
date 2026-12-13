# MicroLab

Программа для захвата видео с камер ToupTek (ToupCamSDK) на C# / .NET 10 / WPF.
Построена из модулей: каждый модуль — отдельная библиотека со своим тестовым приложением и тестами.

## Требования

- Windows 10/11 x64, .NET SDK 10 (`winget install Microsoft.DotNet.SDK.10`)
- VS Code + расширение **C# Dev Kit** (`ms-dotnettools.csdevkit`)
- ffmpeg в PATH: `winget install Gyan.FFmpeg` (без него работают предпросмотр и снимки, запись видео — нет)
- Драйвер камеры: `ToupCamSDK\win\drivers`
- ToupCamSDK по пути `D:\MicroscopeSoft\MicroLab\ToupCamSDK`. Другой путь:
  `dotnet build -p:ToupCamSdkDir=C:\путь\к\ToupCamSDK` или правка `Directory.Build.props`.
  Из SDK берутся `dotnet\toupcam.cs` (компилируется в модуль) и `win\x64\toupcam.dll` (копируется в bin).

## Сборка и запуск

```
dotnet build
dotnet test tests/MicroLab.Tests
dotnet test tests/MicroLab.Imaging.Tests
dotnet run --project src/MicroLab.App            # реальная камера
dotnet run --project src/MicroLab.App -- --sim   # плюс эмулятор камеры
dotnet run --project samples/Recording.TestApp -- --sim --seconds 5 --codec H264
```
В VS Code: F5 и выбор конфигурации (MicroLab, MicroLab (эмулятор), тестовые приложения).

## Структура

| Проект | Назначение |
|---|---|
| `src/MicroLab.Core` | Общие типы и интерфейсы: `Frame`, `ICamera`, `ICameraProvider`, `ResolutionPolicy`, `IMicroLabModule` |
| `src/MicroLab.Camera.ToupTek` | Камеры ToupTek через `toupcam.cs` (RGB32, pull-режим с callback) |
| `src/MicroLab.Camera.Simulated` | Эмулятор камеры: тестовая картинка, имитация сбоя — для тестов и работы без камеры |
| `src/MicroLab.Recording` | Запись видео через ffmpeg (H.264 mp4, MJPEG avi, FFV1 mkv без потерь), PNG-снимки |
| `src/MicroLab.Capture` | `CaptureSession`: открыть камеру, выбрать разрешение (не меньше 1920x1080), запись, снимок, реакция на сбой |
| `src/MicroLab.Imaging` | JSON sidecar: геометрия фигур и линейки в пикселях исходного кадра, метаданные снимка, пул временных буферов и ограниченный пул кадров камеры |
| `src/MicroLab.Measurement` | Платформонезависимые модели измерительных фигур и геометрия |
| `src/MicroLab.Wpf` | WPF-компоненты: `FramePresenter`, `CameraView` |
| `src/MicroLab.App` | Основная программа (MVVM, DI) |
| `samples/Camera.TestApp` | Тестовое приложение модуля камеры: список, разрешение, предпросмотр |
| `samples/Recording.TestApp` | Консольное тестовое приложение записи |
| `tests/MicroLab.Tests` | xUnit-тесты на эмуляторе |

Зависимости идут только «вниз»: App → Wpf/Imaging/Capture; Imaging → Measurement/Core; Wpf → Imaging/Measurement/Core; Capture → Recording/Camera.* → Imaging/Core; Recording → Core. Библиотеки, кроме Wpf и App, не зависят от WPF и собираются как `net10.0`.

## Правила разрешения и записи

- Показываются только разрешения не меньше 1920x1080, по умолчанию выбирается наименьшее из них. Если камера таких не имеет — показываются все и выводится предупреждение.
- Запись идёт с постоянной частотой: раз в 1/fps берётся последний кадр (медленная камера — кадр повторяется, быстрая — лишние пропускаются). Поэтому длительность файла равна реальному времени. Частота 0 — по измеренной частоте камеры.
- Во время записи смена разрешения заблокирована. При отключении камеры запись останавливается, файл сохраняется.
- Файлы: `video\video_ггггММдд_ЧЧммсс.mp4`, `snap_..._fff.png` рядом с программой (папку можно сменить).

## Как добавить новый модуль

1. `dotnet new classlib -n MicroLab.Имя -o src/MicroLab.Имя` → `dotnet sln add ...`, ссылка на `MicroLab.Core`.
2. Класс `ИмяModule : IMicroLabModule`, в `Register` — регистрация сервисов модуля.
3. Тестовое приложение в `samples/` и тесты в `tests/MicroLab.Tests` (на эмуляторе камеры).
4. Подключение в основной программе: строка `services.AddModule<ИмяModule>()` в `App.xaml.cs`.
5. Если нужен UI — WPF-код в самом модуле (`net10.0-windows`) или в `MicroLab.Wpf`.

Версии NuGet-пакетов задаются централизованно в `Directory.Packages.props` (в csproj — без `Version`).

## Заметки по развитию

- `MicroLab.Imaging` разделяет временный пул (`ArrayPool<byte>`) для обработки и ограниченный пул полноразмерных кадров камеры. Источник камеры владеет опубликованным кадром, потребители получают `FrameLease` через `ICamera.AcquireLatestFrame()` и обязаны его освобождать. Событие `FrameArrived` — только сигнал без владения кадром. Общий пул кадров ограничен четырьмя массивами и 128 МиБ; если свободного слота нет, камера пропускает кадр, а не выделяет память без ограничения. Фото, UI-превью и видеозапись удерживают lease только на время чтения/копирования.
- Новые производители камер — отдельный модуль с `ICameraProvider`; остальная программа не меняется.
