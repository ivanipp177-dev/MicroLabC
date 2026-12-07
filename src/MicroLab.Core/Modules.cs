using Microsoft.Extensions.DependencyInjection;

namespace MicroLab.Core;

/// <summary>
/// Модуль MicroLab. Каждая библиотека с функционалом предоставляет один класс-модуль,
/// который регистрирует свои сервисы. Основная программа и тестовые приложения
/// подключают нужные модули через <see cref="ModuleServiceCollectionExtensions.AddModule{T}"/>.
/// </summary>
public interface IMicroLabModule
{
    string Name { get; }
    void Register(IServiceCollection services);
}

public static class ModuleServiceCollectionExtensions
{
    public static IServiceCollection AddModule<T>(this IServiceCollection services) where T : IMicroLabModule, new()
        => services.AddModule(new T());

    public static IServiceCollection AddModule(this IServiceCollection services, IMicroLabModule module)
    {
        module.Register(services);
        services.AddSingleton(module);
        return services;
    }
}
