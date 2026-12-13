using System.IO;
using Microsoft.Extensions.Logging;

namespace MicroLab.App;

/// <summary>Небольшой ежедневный файловый sink для диагностического журнала приложения.</summary>
internal sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly object _sync = new();
    private readonly string _directory;
    private StreamWriter? _writer;
    private DateOnly _writerDate;
    private bool _disposed;

    public FileLoggerProvider(string directory) => _directory = directory;

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    private void Write(LogLevel level, string category, EventId eventId, string message, Exception? exception)
    {
        if (level < LogLevel.Information || level == LogLevel.None) return;
        lock (_sync)
        {
            if (_disposed) return;
            try
            {
                var now = DateTimeOffset.Now;
                EnsureWriter(DateOnly.FromDateTime(now.LocalDateTime));
                _writer!.WriteLine($"{now:O} [{level}] {category} ({eventId.Id}) {message}");
                if (exception is not null) _writer.WriteLine(exception.ToString());
            }
            catch
            {
                // Logging must never bring down camera/UI operations (e.g. full disk).
            }
        }
    }

    private void EnsureWriter(DateOnly date)
    {
        if (_writer is not null && _writerDate == date) return;
        _writer?.Dispose();
        _writer = null;
        Directory.CreateDirectory(_directory);
        string path = Path.Combine(_directory, $"microlab-{date:yyyyMMdd}.log");
        var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        _writer = new StreamWriter(stream) { AutoFlush = true };
        _writerDate = date;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _writer?.Dispose();
            _writer = null;
        }
    }

    private sealed class FileLogger(FileLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information && logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            owner.Write(logLevel, category, eventId, formatter(state, exception), exception);
        }
    }
}
