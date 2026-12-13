using MicroLab.Core;
using Microsoft.Extensions.DependencyInjection;

namespace MicroLab.Calibration;

/// <summary>Регистрирует сервис калибровки в контейнере приложения.</summary>
public sealed class CalibrationModule : IMicroLabModule
{
    public string Name => "Калибровка масштаба";

    public void Register(IServiceCollection services) =>
        services.AddSingleton<ICalibrationService, CalibrationService>();
}
