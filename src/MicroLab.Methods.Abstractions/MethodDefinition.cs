namespace MicroLab.Methods.Abstractions;

public sealed record MethodStepDefinition(
    string Id,
    string Title,
    string Summary,
    IReadOnlyList<string> Instructions,
    string? IllustrationKey = null,
    string? Caution = null);

public interface IMicroscopeMethod
{
    string Id { get; }
    string Name { get; }
    string Summary { get; }
    IReadOnlyList<MethodStepDefinition> Steps { get; }
}

public interface IMethodCatalog
{
    IReadOnlyList<IMicroscopeMethod> Methods { get; }
    IMicroscopeMethod? Find(string id);
}

public sealed class MethodCatalog(IEnumerable<IMicroscopeMethod> methods) : IMethodCatalog
{
    private readonly IReadOnlyList<IMicroscopeMethod> _methods = methods
        .OrderBy(method => method.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();

    public IReadOnlyList<IMicroscopeMethod> Methods => _methods;
    public IMicroscopeMethod? Find(string id) => _methods.FirstOrDefault(method =>
        string.Equals(method.Id, id, StringComparison.OrdinalIgnoreCase));
}
