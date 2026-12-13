namespace MicroLab.Hardware.Abstractions;

public sealed record HardwareActionRequest(string Id, string Instruction, IReadOnlyDictionary<string, string>? Parameters = null);

public enum HardwareActionDisposition
{
    Completed,
    RequiresOperator,
    Unsupported,
}

public sealed record HardwareActionResult(HardwareActionDisposition Disposition, string Message);

/// <summary>Executes a method's hardware action. Implementations must report honestly what was physically applied.</summary>
public interface IHardwareActionAdapter
{
    string Name { get; }
    ValueTask<HardwareActionResult> ExecuteAsync(HardwareActionRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Default adapter for equipment without a software control interface. It never pretends to move
/// microscope controls; it returns the instruction for the operator to perform physically.
/// </summary>
public sealed class ManualHardwareActionAdapter : IHardwareActionAdapter
{
    public string Name => "Ручное управление";

    public ValueTask<HardwareActionResult> ExecuteAsync(HardwareActionRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(request.Instruction))
            return ValueTask.FromResult(new HardwareActionResult(HardwareActionDisposition.Unsupported,
                "Для ручного действия не задана инструкция."));
        return ValueTask.FromResult(new HardwareActionResult(HardwareActionDisposition.RequiresOperator,
            request.Instruction.Trim()));
    }
}
