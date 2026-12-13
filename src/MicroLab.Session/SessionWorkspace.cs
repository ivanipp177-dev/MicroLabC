using System.IO;
using System.Text.Json;

namespace MicroLab.Session;

/// <summary>A persisted folder containing session metadata and an append-only event journal.</summary>
public sealed class SessionWorkspace
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly object _sync = new();
    private readonly string _metadataPath;
    private readonly string _eventsPath;
    private readonly List<SessionEvent> _events = [];

    private SessionWorkspace(SessionRecord record)
    {
        Record = record;
        _metadataPath = Path.Combine(record.Folder, "session.json");
        _eventsPath = Path.Combine(record.Folder, "events.jsonl");
    }

    public SessionRecord Record { get; private set; }
    public IReadOnlyList<SessionEvent> Events
    {
        get { lock (_sync) return _events.ToArray(); }
    }

    public event EventHandler<SessionEvent>? EventAdded;

    public static SessionWorkspace Create(string parentFolder, string sample, string operatorName)
    {
        if (string.IsNullOrWhiteSpace(sample)) throw new ArgumentException("Укажите образец.", nameof(sample));
        if (string.IsNullOrWhiteSpace(operatorName)) throw new ArgumentException("Укажите оператора.", nameof(operatorName));
        if (string.IsNullOrWhiteSpace(parentFolder)) throw new ArgumentException("Укажите папку сеансов.", nameof(parentFolder));

        string parent = Path.GetFullPath(parentFolder.Trim());
        Directory.CreateDirectory(parent);
        DateTimeOffset now = DateTimeOffset.Now;
        string baseName = $"{now:yyyyMMdd_HHmmss}_{Sanitize(sample)}";
        string folder = Path.Combine(parent, baseName);
        for (int suffix = 2; Directory.Exists(folder); suffix++)
            folder = Path.Combine(parent, $"{baseName}_{suffix}");
        Directory.CreateDirectory(folder);

        var workspace = new SessionWorkspace(new SessionRecord(Guid.NewGuid(), sample.Trim(), operatorName.Trim(),
            folder, now));
        workspace.SaveRecord();
        workspace.AppendEvent("session", $"Сеанс создан. Образец: {workspace.Record.Sample}; оператор: {workspace.Record.Operator}.");
        return workspace;
    }

    public SessionEvent AppendEvent(string category, string message, string? methodId = null, string? stepId = null)
    {
        if (string.IsNullOrWhiteSpace(category)) throw new ArgumentException("Укажите категорию события.", nameof(category));
        if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("Текст события не может быть пустым.", nameof(message));

        var entry = new SessionEvent(Guid.NewGuid(), DateTimeOffset.Now, category.Trim(), message.Trim(), methodId, stepId);
        lock (_sync)
        {
            _events.Add(entry);
            File.AppendAllText(_eventsPath, JsonSerializer.Serialize(entry) + Environment.NewLine);
        }
        EventAdded?.Invoke(this, entry);
        return entry;
    }

    public IReadOnlyList<SessionEvent> ReadEvents()
    {
        lock (_sync)
        {
            if (!File.Exists(_eventsPath)) return [];
            var result = new List<SessionEvent>();
            foreach (string line in File.ReadLines(_eventsPath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    var entry = JsonSerializer.Deserialize<SessionEvent>(line);
                    if (entry is not null) result.Add(entry);
                }
                catch (JsonException)
                {
                    // Keep the readable portion of the journal if the final line was interrupted.
                }
            }
            return result;
        }
    }

    public void End()
    {
        lock (_sync)
        {
            if (Record.EndedAt is not null) return;
            Record = Record with { EndedAt = DateTimeOffset.Now };
            SaveRecord();
        }
        AppendEvent("session", "Сеанс завершён.");
    }

    private void SaveRecord()
    {
        string tempPath = _metadataPath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(Record, JsonOptions));
        File.Move(tempPath, _metadataPath, overwrite: true);
    }

    private static string Sanitize(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        string sanitized = new(value.Trim().Where(c => !invalid.Contains(c) && !char.IsControl(c)).ToArray());
        sanitized = string.Join('_', sanitized.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
        return string.IsNullOrWhiteSpace(sanitized) ? "sample" : sanitized;
    }
}
