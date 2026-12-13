namespace MicroLab.Methods.Abstractions;

/// <summary>Mutable progress for a checklist-driven method. Hardware actions are confirmed by the operator.</summary>
public sealed class ManualMethodRun(IMicroscopeMethod method)
{
    private readonly HashSet<string> _completed = new(StringComparer.OrdinalIgnoreCase);

    public IMicroscopeMethod Method { get; } = method;
    public IReadOnlySet<string> CompletedStepIds => _completed;
    public int CompletedCount => _completed.Count;
    public bool IsCompleted => Method.Steps.Count > 0 && _completed.Count == Method.Steps.Count;

    public event EventHandler<MethodStepProgressEventArgs>? ProgressChanged;

    public bool IsStepCompleted(string stepId) => _completed.Contains(stepId);

    public void SetStepCompleted(string stepId, bool completed)
    {
        if (!Method.Steps.Any(step => string.Equals(step.Id, stepId, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"Методика «{Method.Id}» не содержит шаг «{stepId}».", nameof(stepId));
        bool changed = completed ? _completed.Add(stepId) : _completed.Remove(stepId);
        if (changed) ProgressChanged?.Invoke(this, new MethodStepProgressEventArgs(stepId, completed, CompletedCount, Method.Steps.Count));
    }
}

public sealed class MethodStepProgressEventArgs(string stepId, bool completed, int completedCount, int totalCount) : EventArgs
{
    public string StepId { get; } = stepId;
    public bool Completed { get; } = completed;
    public int CompletedCount { get; } = completedCount;
    public int TotalCount { get; } = totalCount;
}
