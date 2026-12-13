using CommunityToolkit.Mvvm.ComponentModel;

namespace MicroLab.App;

public sealed partial class MethodPermissionItem(string id, string name) : ObservableObject
{
    public string Id { get; } = id;
    public string Name { get; } = name;

    [ObservableProperty]
    private bool _isAllowed;
}
