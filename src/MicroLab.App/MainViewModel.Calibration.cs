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
using MicroLab.Calibration;
using MicroLab.Core;
using MicroLab.Imaging;
using MicroLab.Recording;
using MicroLab.Wpf;
using Microsoft.Extensions.Logging;

using MicroLab.Measurement;
using CalibrationRecordModel = MicroLab.Calibration.CalibrationRecord;

namespace MicroLab.App;

public sealed partial class MainViewModel
{
    public BitmapSource? GetCalibrationImage()
    {
        EnsureAdminCalibrationAccess();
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

    public string? GetCalibrationCameraId() =>
        (SelectedWorkspaceTab as SnapshotTab)?.Metadata?.CalibrationKey?.CameraId ??
        (SelectedWorkspaceTab as SnapshotTab)?.Metadata?.Camera?.DeviceId ??
        _session.Camera?.Info.Id ?? SelectedCamera?.Id;

    public IReadOnlyList<Resolution> GetCalibrationSupportedResolutions()
    {
        string? cameraId = GetCalibrationCameraId();
        CameraInfo? info = _session.Camera?.Info is { } active && active.Id == cameraId
            ? active
            : Cameras.FirstOrDefault(camera => camera.Id == cameraId);
        if (info is not null) return info.Resolutions;
        return SelectedWorkspaceTab is SnapshotTab snapshot
            ? [new Resolution(0, snapshot.Image.PixelWidth, snapshot.Image.PixelHeight)]
            : Array.Empty<Resolution>();
    }

    public IReadOnlyList<CalibrationRecordModel> GetCalibrationRecords()
    {
        EnsureAdminCalibrationAccess();
        return _preferences.Calibrations.ToArray();
    }

    public void SaveCalibrationRecords(IEnumerable<CalibrationRecordModel> records)
    {
        EnsureAdminCalibrationAccess();
        _preferences.Calibrations = records.ToList();
        _calibrationService.ReplaceRecords(_preferences.Calibrations);
        _preferences.Save();
        NotifyCalibrationState();
    }

    private void EnsureAdminCalibrationAccess()
    {
        if (!_identity.IsAdmin) throw new UnauthorizedAccessException("Калибровка доступна только Admin.");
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

}
