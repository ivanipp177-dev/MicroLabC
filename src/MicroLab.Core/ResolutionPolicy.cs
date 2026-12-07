namespace MicroLab.Core;

/// <summary>Правила выбора разрешения.</summary>
public static class ResolutionPolicy
{
    /// <summary>Минимальное разрешение видео по умолчанию.</summary>
    public const int DefaultMinWidth = 1920;
    public const int DefaultMinHeight = 1080;

    /// <summary>
    /// Разрешения не меньше minWidth x minHeight, по возрастанию площади.
    /// Если подходящих нет — все разрешения, а <paramref name="found"/> = false.
    /// </summary>
    public static IReadOnlyList<Resolution> AtLeast(IEnumerable<Resolution> all, int minWidth, int minHeight, out bool found)
    {
        var list = all.ToList();
        var ok = list.Where(r => r.Width >= minWidth && r.Height >= minHeight).ToList();
        found = ok.Count > 0;
        return (found ? ok : list).OrderBy(r => r.Area).ToList();
    }
}
