using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MicroLab.Core;

namespace MicroLab.App;

public sealed partial class CameraSettingsDraft : ObservableObject
{
    private readonly Resolution? _savedVideoResolution;
    private readonly Resolution? _savedPhotoResolution;

    public CameraSettingsDraft(
        IReadOnlyList<CameraInfo> cameras,
        CameraInfo? selectedCamera,
        bool isCameraOpen,
        bool isRecording,
        Resolution? videoResolution,
        Resolution? photoResolution,
        bool autoExposureOnStartup)
    {
        foreach (var camera in cameras) Cameras.Add(camera);
        IsCameraOpen = isCameraOpen;
        IsRecording = isRecording;
        _savedVideoResolution = videoResolution;
        _savedPhotoResolution = photoResolution;
        _autoExposureOnStartup = autoExposureOnStartup;
        _selectedCamera = selectedCamera;
        UpdateResolutions(selectedCamera, videoResolution, photoResolution);
    }

    public ObservableCollection<CameraInfo> Cameras { get; } = [];
    public ObservableCollection<Resolution> Resolutions { get; } = [];
    public bool IsCameraOpen { get; private set; }
    public bool IsRecording { get; private set; }
    public bool CanChangeCamera => !IsRecording;
    public bool CanChangeVideo => !IsRecording;
    public bool CanChangePhoto => SelectedCamera is not null && Resolutions.Count > 0;
    public bool CanOpenCamera => SelectedCamera is not null && !IsRecording;
    public bool CanCloseCamera => IsCameraOpen;
    public bool CanRefreshCameras => !IsRecording;

    [ObservableProperty] private CameraInfo? _selectedCamera;
    [ObservableProperty] private Resolution? _videoResolution;
    [ObservableProperty] private Resolution? _photoResolution;
    [ObservableProperty] private bool _autoExposureOnStartup;

    partial void OnSelectedCameraChanged(CameraInfo? value)
    {
        UpdateResolutions(value, _savedVideoResolution, _savedPhotoResolution);
        OnPropertyChanged(nameof(CanChangePhoto));
        OnPropertyChanged(nameof(CanOpenCamera));
    }

    public void UpdateCameras(IReadOnlyList<CameraInfo> cameras, CameraInfo? selectedCamera)
    {
        Cameras.Clear();
        foreach (var camera in cameras) Cameras.Add(camera);
        SelectedCamera = selectedCamera is null
            ? null
            : Cameras.FirstOrDefault(camera => SameCamera(camera, selectedCamera));
        OnPropertyChanged(nameof(CanChangePhoto));
        OnPropertyChanged(nameof(CanOpenCamera));
    }

    public void UpdateCameraState(bool isOpen, bool isRecording)
    {
        IsCameraOpen = isOpen;
        IsRecording = isRecording;
        OnPropertyChanged(nameof(IsCameraOpen));
        OnPropertyChanged(nameof(IsRecording));
        OnPropertyChanged(nameof(CanChangeCamera));
        OnPropertyChanged(nameof(CanChangeVideo));
        OnPropertyChanged(nameof(CanOpenCamera));
        OnPropertyChanged(nameof(CanCloseCamera));
        OnPropertyChanged(nameof(CanRefreshCameras));
    }

    private void UpdateResolutions(CameraInfo? camera, Resolution? preferredVideo, Resolution? preferredPhoto)
    {
        Resolutions.Clear();
        if (camera is null)
        {
            VideoResolution = null;
            PhotoResolution = null;
            return;
        }

        foreach (var resolution in camera.Resolutions.Distinct().OrderBy(r => r.Area).ThenBy(r => r.Width))
            Resolutions.Add(resolution);

        Resolution? Find(Resolution? preferred) => preferred is { } r && Resolutions.Contains(r) ? r : null;
        Resolution? defaultVideo = Resolutions.Count == 0
            ? null
            : ResolutionPolicy.AtLeast(Resolutions,
                ResolutionPolicy.DefaultMinWidth, ResolutionPolicy.DefaultMinHeight, out _).FirstOrDefault();
        VideoResolution = Find(preferredVideo) ?? defaultVideo;
        PhotoResolution = Find(preferredPhoto) ?? VideoResolution;
    }

    private static bool SameCamera(CameraInfo left, CameraInfo right) =>
        left.Provider == right.Provider && left.Id == right.Id;
}
