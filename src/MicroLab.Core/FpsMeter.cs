using System.Diagnostics;

namespace MicroLab.Core;

/// <summary>Потокобезопасный измеритель частоты кадров по скользящему окну.</summary>
public sealed class FpsMeter
{
    private readonly Queue<long> _ticks = new();
    private readonly long _window;
    private readonly object _lock = new();

    public FpsMeter(TimeSpan? window = null)
    {
        _window = (long)((window ?? TimeSpan.FromSeconds(2)).TotalSeconds * Stopwatch.Frequency);
    }

    public void Tick()
    {
        long now = Stopwatch.GetTimestamp();
        lock (_lock)
        {
            _ticks.Enqueue(now);
            while (_ticks.Count > 0 && now - _ticks.Peek() > _window) _ticks.Dequeue();
        }
    }

    public double Fps
    {
        get
        {
            lock (_lock)
            {
                long now = Stopwatch.GetTimestamp();
                while (_ticks.Count > 0 && now - _ticks.Peek() > _window) _ticks.Dequeue();
                if (_ticks.Count < 2) return 0;
                double span = (now - _ticks.Peek()) / (double)Stopwatch.Frequency;
                return span > 0 ? (_ticks.Count - 1) / span : 0;
            }
        }
    }

    public void Reset()
    {
        lock (_lock) _ticks.Clear();
    }
}
