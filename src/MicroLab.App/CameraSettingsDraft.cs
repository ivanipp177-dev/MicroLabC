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
        bool canChangeCamera,
        bool canChangeVideo,
        Resolution? videoResolution,
        Resolution? photoResolution,
        bool autoExposureOnStartup)
    {
        Cameras = cameras;
        CanChangeCamera = canChangeCamera;
        CanChangeVideo = canChangeVideo;
        _savedVideoResolution = videoResolution;
        _savedPhotoResolution = photoResolution;
        _autoExposureOnStartup = autoExposureOnStartup;
        _selectedCamera = selectedCamera;
        UpdateResolutions(selectedCamera, videoResolution, photoResolution);
    }

    public IReadOnlyList<CameraInfo> Cameras { get; }
    public ObservableCollection<Resolution> Resolutions { get; } = [];
    public bool CanChangeCamera { get; }
    public bool CanChangeVideo { get; }
    public bool CanChangePhoto => SelectedCamera is not null && Resolutions.Count > 0;

    [ObservableProperty] private CameraInfo? _selectedCamera;
    [ObservableProperty] private Resolution? _videoResolution;
    [ObservableProperty] private Resolution? _photoResolution;
    [ObservableProperty] private bool _autoExposureOnStartup;

    partial void OnSelectedCameraChanged(CameraInfo? value)
    {
        UpdateResolutions(value, _savedVideoResolution, _savedPhotoResolution);
        OnPropertyChanged(nameof(CanChangePhoto));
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
}
