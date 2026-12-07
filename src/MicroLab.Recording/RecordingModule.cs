using MicroLab.Core;
using Microsoft.Extensions.DependencyInjection;

namespace MicroLab.Recording;

/// <summary>Модуль записи. Сервисов не регистрирует: классы статические/создаются по месту.</summary>
public sealed class RecordingModule : IMicroLabModule
{
    public string Name => "Запись видео и снимков";
    public void Register(IServiceCollection services) { }
}
