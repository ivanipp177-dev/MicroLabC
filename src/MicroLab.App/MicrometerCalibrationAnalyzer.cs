using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MicroLab.App;

/// <summary>Измерение, полученное по шкале с минимальным шагом 10 мкм.</summary>
public sealed record MicrometerCalibrationResult(
    int DetectedMarks,
    int MinimumIntervals,
    double DistanceBetweenExtremeMarksPixels,
    double MicrometersPerPixel,
    double ScaleAngleDegrees,
    double MarkPitchPixels);

/// <summary>Сохранённая калибровка объектива для конкретного разрешения кадра.</summary>
public sealed record CalibrationRecord(
    int ObjectiveMagnification,
    int Width,
    int Height,
    double MicrometersPerPixel,
    int MinimumIntervals,
    double ScaleAngleDegrees,
    DateTimeOffset CalibratedAt);

/// <summary>
/// Находит длинные параллельные риски микрометра, оценивает их наклон и измеряет
/// расстояние между крайними обнаруженными рисками в проекции на ось шкалы.
/// </summary>
public static class MicrometerCalibrationAnalyzer
{
    private sealed record Mark(double X, double Y, double Angle, double Length, double Aspect, int PixelCount);

    public static MicrometerCalibrationResult Analyze(BitmapSource source, double micrometersPerDivision = 10)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!double.IsFinite(micrometersPerDivision) || micrometersPerDivision <= 0)
            throw new ArgumentOutOfRangeException(nameof(micrometersPerDivision));

        int width = source.PixelWidth;
        int height = source.PixelHeight;
        if (width < 64 || height < 64)
            throw new InvalidOperationException("Изображение слишком мало для надёжного распознавания шкалы.");

        var gray = new FormatConvertedBitmap(source, PixelFormats.Gray8, null, 0);
        gray.Freeze();
        int stride = width;
        var pixels = new byte[checked(stride * height)];
        gray.CopyPixels(pixels, stride, 0);
        byte threshold = FindOtsuThreshold(pixels);
        var marks = FindElongatedComponents(pixels, width, height, threshold);

        if (marks.Count < 6)
            throw new InvalidOperationException("Не удалось уверенно найти деления шкалы. Увеличьте шкалу в кадре и убедитесь, что риски контрастны.");

        double theta = FindDominantOrientation(marks, height, out double orientationCoherence);
        if (orientationCoherence < 0.72)
            throw new InvalidOperationException("Линии на изображении имеют несколько направлений. Выберите кадр, где шкала различима.");

        var aligned = marks
            .Where(mark => AngleDifference(mark.Angle, theta) <= DegreesToRadians(12))
            .ToList();
        if (aligned.Count < 6)
            throw new InvalidOperationException("Недостаточно параллельных отметок шкалы для расчёта.");

        // Центры штрихов должны лежать примерно на одной поперечной линии. Это
        // отсекает, например, вертикальные штрихи водяного знака под шкалой.
        double markAxisX = Math.Cos(theta);
        double markAxisY = Math.Sin(theta);
        var centers = aligned
            .Select(mark => mark.X * markAxisX + mark.Y * markAxisY)
            .OrderBy(value => value)
            .ToArray();
        double clusterWidth = Math.Max(24, Math.Min(width, height) * 0.16);
        (int Start, int End) cluster = FindLargestWindow(centers, clusterWidth);
        if (cluster.End - cluster.Start < 5)
            throw new InvalidOperationException("Не удалось выделить отдельную линейную шкалу на изображении.");

        double centerMedian = Median(centers[cluster.Start..(cluster.End + 1)]);
        aligned = aligned
            .Where(mark => Math.Abs(mark.X * markAxisX + mark.Y * markAxisY - centerMedian) <= clusterWidth / 2)
            .ToList();

        // Направление шкалы перпендикулярно штрихам. Проекция на эту ось
        // автоматически учитывает наклон шкалы относительно строк/столбцов кадра.
        double scaleAxisX = -Math.Sin(theta);
        double scaleAxisY = Math.Cos(theta);
        var positions = aligned
            .Select(mark => mark.X * scaleAxisX + mark.Y * scaleAxisY)
            .OrderBy(value => value)
            .ToList();
        positions = MergeNearPositions(positions, Math.Max(1.25, Math.Min(width, height) * 0.0015));
        if (positions.Count < 6)
            throw new InvalidOperationException("Найдено слишком мало отдельных делений шкалы.");

        double[] gaps = positions.Zip(positions.Skip(1), (left, right) => right - left)
            .Where(gap => gap > 0)
            .OrderBy(gap => gap)
            .ToArray();
        double pitch = Quantile(gaps, 0.25);
        for (int iteration = 0; iteration < 4; iteration++)
        {
            var corrected = gaps.Select(gap => gap / Math.Max(1, Math.Round(gap / pitch)))
                .Where(value => value >= pitch * 0.55 && value <= pitch * 1.6)
                .ToArray();
            if (corrected.Length == 0) break;
            pitch = Median(corrected);
        }

        if (!double.IsFinite(pitch) || pitch < 1.5)
            throw new InvalidOperationException("Деления слишком близки друг к другу для точного измерения в этом разрешении.");

        double distance = positions[^1] - positions[0];
        int intervalCount = (int)Math.Round(distance / pitch, MidpointRounding.AwayFromZero);
        if (intervalCount < 5 || distance <= 0)
            throw new InvalidOperationException("Недостаточная длина видимой шкалы: нужны как минимум пять минимальных интервалов.");

        // Проверяем регулярность шага, разрешая пропущенные отметки (кратные шаги).
        double[] residuals = gaps.Select(gap =>
        {
            double multiple = Math.Max(1, Math.Round(gap / pitch));
            return Math.Abs(gap - multiple * pitch) / pitch;
        }).ToArray();
        if (Median(residuals) > 0.28)
            throw new InvalidOperationException("Деления шкалы распознаны неравномерно. Проверьте резкость и отсутствие посторонних линий.");

        double angleDegrees = NormalizeAngle((theta * 180 / Math.PI) + 90);
        double micrometersPerPixel = micrometersPerDivision * intervalCount / distance;
        return new MicrometerCalibrationResult(
            positions.Count,
            intervalCount,
            distance,
            micrometersPerPixel,
            angleDegrees,
            pitch);
    }

    private static List<Mark> FindElongatedComponents(byte[] pixels, int width, int height, byte threshold)
    {
        int length = checked(width * height);
        var visited = new bool[length];
        var queue = new int[length];
        var marks = new List<Mark>();
        double minLength = Math.Min(width, height) * 0.05;

        for (int start = 0; start < length; start++)
        {
            if (visited[start] || pixels[start] > threshold) continue;
            int head = 0, tail = 0;
            queue[tail++] = start;
            visited[start] = true;
            long count = 0;
            double sumX = 0, sumY = 0, sumXX = 0, sumYY = 0, sumXY = 0;

            while (head < tail)
            {
                int index = queue[head++];
                int x = index % width;
                int y = index / width;
                count++;
                sumX += x;
                sumY += y;
                sumXX += (double)x * x;
                sumYY += (double)y * y;
                sumXY += (double)x * y;

                int y0 = Math.Max(0, y - 1), y1 = Math.Min(height - 1, y + 1);
                int x0 = Math.Max(0, x - 1), x1 = Math.Min(width - 1, x + 1);
                for (int ny = y0; ny <= y1; ny++)
                {
                    int row = ny * width;
                    for (int nx = x0; nx <= x1; nx++)
                    {
                        int neighbor = row + nx;
                        if (!visited[neighbor] && pixels[neighbor] <= threshold)
                        {
                            visited[neighbor] = true;
                            queue[tail++] = neighbor;
                        }
                    }
                }
            }

            if (count < 20) continue;
            double meanX = sumX / count, meanY = sumY / count;
            double xx = Math.Max(0, sumXX / count - meanX * meanX);
            double yy = Math.Max(0, sumYY / count - meanY * meanY);
            double xy = sumXY / count - meanX * meanY;
            double discriminant = Math.Sqrt(Math.Max(0, (xx - yy) * (xx - yy) + 4 * xy * xy));
            double major = Math.Max(0, (xx + yy + discriminant) / 2);
            double minor = Math.Max(0, (xx + yy - discriminant) / 2);
            double componentLength = Math.Sqrt(12 * major);
            double aspect = Math.Sqrt(major / Math.Max(0.05, minor));
            if (componentLength < minLength || aspect < 3.5) continue;

            double angle = 0.5 * Math.Atan2(2 * xy, xx - yy);
            marks.Add(new Mark(meanX, meanY, angle, componentLength, aspect, (int)count));
        }
        return marks;
    }

    private static double FindDominantOrientation(IReadOnlyList<Mark> marks, int height, out double coherence)
    {
        double sumCos = 0, sumSin = 0, totalWeight = 0;
        double maxWeight = Math.Min(height * 0.5, marks.Max(mark => mark.Length));
        foreach (var mark in marks)
        {
            double weight = Math.Min(mark.Length, maxWeight);
            sumCos += weight * Math.Cos(2 * mark.Angle);
            sumSin += weight * Math.Sin(2 * mark.Angle);
            totalWeight += weight;
        }
        coherence = totalWeight <= 0 ? 0 : Math.Sqrt(sumCos * sumCos + sumSin * sumSin) / totalWeight;
        return 0.5 * Math.Atan2(sumSin, sumCos);
    }

    private static (int Start, int End) FindLargestWindow(double[] sortedValues, double width)
    {
        int bestStart = 0, bestEnd = -1, end = 0;
        for (int start = 0; start < sortedValues.Length; start++)
        {
            if (end < start) end = start;
            while (end + 1 < sortedValues.Length && sortedValues[end + 1] - sortedValues[start] <= width)
                end++;
            if (end - start > bestEnd - bestStart)
            {
                bestStart = start;
                bestEnd = end;
            }
        }
        return (bestStart, bestEnd);
    }

    private static List<double> MergeNearPositions(List<double> sorted, double tolerance)
    {
        if (sorted.Count == 0) return sorted;
        var merged = new List<double> { sorted[0] };
        int groupCount = 1;
        for (int i = 1; i < sorted.Count; i++)
        {
            if (sorted[i] - merged[^1] <= tolerance)
            {
                merged[^1] = (merged[^1] * groupCount + sorted[i]) / (groupCount + 1);
                groupCount++;
            }
            else
            {
                merged.Add(sorted[i]);
                groupCount = 1;
            }
        }
        return merged;
    }

    private static byte FindOtsuThreshold(byte[] pixels)
    {
        var histogram = new long[256];
        foreach (byte value in pixels) histogram[value]++;
        long total = pixels.LongLength;
        double totalSum = 0;
        for (int i = 0; i < histogram.Length; i++) totalSum += i * (double)histogram[i];
        long backgroundCount = 0;
        double backgroundSum = 0, maxVariance = -1;
        int best = 160;
        for (int i = 0; i < histogram.Length; i++)
        {
            backgroundCount += histogram[i];
            if (backgroundCount == 0) continue;
            long foregroundCount = total - backgroundCount;
            if (foregroundCount == 0) break;
            backgroundSum += i * (double)histogram[i];
            double backgroundMean = backgroundSum / backgroundCount;
            double foregroundMean = (totalSum - backgroundSum) / foregroundCount;
            double difference = backgroundMean - foregroundMean;
            double variance = (double)backgroundCount * foregroundCount * difference * difference;
            if (variance > maxVariance)
            {
                maxVariance = variance;
                best = i;
            }
        }
        return (byte)Math.Clamp(best, 32, 245);
    }

    private static double Quantile(double[] sorted, double fraction) =>
        sorted[Math.Clamp((int)Math.Floor((sorted.Length - 1) * fraction), 0, sorted.Length - 1)];

    private static double Median(double[] values)
    {
        if (values.Length == 0) return 0;
        var sorted = (double[])values.Clone();
        Array.Sort(sorted);
        return MedianSorted(sorted);
    }

    private static double Median(IReadOnlyList<double> sorted)
    {
        if (sorted.Count == 0) return 0;
        int middle = sorted.Count / 2;
        return sorted.Count % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2 : sorted[middle];
    }

    private static double MedianSorted(double[] sorted)
    {
        int middle = sorted.Length / 2;
        return sorted.Length % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2 : sorted[middle];
    }

    private static double AngleDifference(double left, double right)
    {
        double difference = Math.Abs(left - right) % Math.PI;
        return Math.Min(difference, Math.PI - difference);
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180;

    private static double NormalizeAngle(double degrees)
    {
        while (degrees > 90) degrees -= 180;
        while (degrees < -90) degrees += 180;
        return degrees;
    }
}
