namespace MicroLab.Measurement;

/// <summary>Платформонезависимые геометрические расчёты для измерительных фигур.</summary>
public static class MeasurementGeometry
{
    /// <summary>Возвращает суммарную длину открытой ломаной в единицах координат.</summary>
    public static double PolylineLength(IReadOnlyList<MeasurementPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        double length = 0;
        for (int i = 1; i < points.Count; i++)
            length += points[i - 1].DistanceTo(points[i]);
        return length;
    }

    /// <summary>
    /// Вычисляет площадь простого замкнутого многоугольника методом шнуровки.
    /// Самопересечения, короткие рёбра и вырожденные площади отклоняются.
    /// Пороговые значения выражены в единицах координат входных точек.
    /// </summary>
    public static bool TryCalculateSimplePolygonArea(
        IReadOnlyList<MeasurementPoint> points,
        out double area,
        double minimumEdgeLength = 1,
        double minimumArea = 0.5)
    {
        ArgumentNullException.ThrowIfNull(points);
        area = 0;
        if (!double.IsFinite(minimumEdgeLength) || minimumEdgeLength < 0 ||
            !double.IsFinite(minimumArea) || minimumArea < 0 || points.Count < 3)
            return false;

        for (int i = 0; i < points.Count; i++)
        {
            MeasurementPoint current = points[i];
            MeasurementPoint next = points[(i + 1) % points.Count];
            if (!IsFinite(current) || current.DistanceTo(next) < minimumEdgeLength) return false;
        }

        for (int first = 0; first < points.Count; first++)
        {
            MeasurementPoint firstEnd = points[(first + 1) % points.Count];
            for (int second = first + 1; second < points.Count; second++)
            {
                if (second == (first + 1) % points.Count || first == (second + 1) % points.Count)
                    continue;
                MeasurementPoint secondEnd = points[(second + 1) % points.Count];
                if (SegmentsIntersect(points[first], firstEnd, points[second], secondEnd)) return false;
            }
        }

        double twiceArea = 0;
        for (int i = 0; i < points.Count; i++)
        {
            MeasurementPoint current = points[i];
            MeasurementPoint next = points[(i + 1) % points.Count];
            twiceArea += current.X * next.Y - next.X * current.Y;
        }
        area = Math.Abs(twiceArea) / 2;
        return double.IsFinite(area) && area >= minimumArea;
    }

    /// <summary>Вписывает окружность в три точки, возвращая false для вырожденного случая.</summary>
    public static bool TryCircumcircle(
        MeasurementPoint first,
        MeasurementPoint second,
        MeasurementPoint third,
        out MeasurementPoint center,
        out double radius)
    {
        double areaTwice = (second.X - first.X) * (third.Y - first.Y)
            - (second.Y - first.Y) * (third.X - first.X);
        double scale = Math.Max(first.DistanceTo(second),
            Math.Max(first.DistanceTo(third), second.DistanceTo(third)));
        if (!IsFinite(first) || !IsFinite(second) || !IsFinite(third) ||
            scale < 1 || Math.Abs(areaTwice) < scale * scale * 1e-5)
        {
            center = default;
            radius = 0;
            return false;
        }

        double firstNorm = first.X * first.X + first.Y * first.Y;
        double secondNorm = second.X * second.X + second.Y * second.Y;
        double thirdNorm = third.X * third.X + third.Y * third.Y;
        double denominator = 2 * (first.X * (second.Y - third.Y)
            + second.X * (third.Y - first.Y)
            + third.X * (first.Y - second.Y));
        if (Math.Abs(denominator) < 1e-10)
        {
            center = default;
            radius = 0;
            return false;
        }

        double centerX = (firstNorm * (second.Y - third.Y)
            + secondNorm * (third.Y - first.Y)
            + thirdNorm * (first.Y - second.Y)) / denominator;
        double centerY = (firstNorm * (third.X - second.X)
            + secondNorm * (first.X - third.X)
            + thirdNorm * (second.X - first.X)) / denominator;
        center = new MeasurementPoint(centerX, centerY);
        radius = center.DistanceTo(first);
        return double.IsFinite(centerX) && double.IsFinite(centerY) && double.IsFinite(radius) && radius >= 1;
    }

    /// <summary>Аппроксимирует эллипс, проходящий через пять точек контура.</summary>
    public static bool TryFitEllipse(
        IReadOnlyList<MeasurementPoint> points,
        out MeasurementPoint center,
        out double axis1,
        out double axis2,
        out double angle)
    {
        center = default;
        axis1 = axis2 = angle = 0;
        if (points is null || points.Count != 5 || points.Any(point => !IsFinite(point)))
            return false;

        double meanX = points.Average(point => point.X);
        double meanY = points.Average(point => point.Y);
        double normalization = points.Max(point => Math.Sqrt(
            (point.X - meanX) * (point.X - meanX) + (point.Y - meanY) * (point.Y - meanY)));
        if (!double.IsFinite(normalization) || normalization < 1) return false;

        // Five generic points constrain the five degrees of freedom of a conic (up to scale).
        // Center and scale the coordinates first to keep the null-space solve numerically stable.
        var matrix = new double[5, 6];
        for (int row = 0; row < 5; row++)
        {
            double x = (points[row].X - meanX) / normalization;
            double y = (points[row].Y - meanY) / normalization;
            matrix[row, 0] = x * x;
            matrix[row, 1] = x * y;
            matrix[row, 2] = y * y;
            matrix[row, 3] = x;
            matrix[row, 4] = y;
            matrix[row, 5] = 1;
        }

        var pivotColumns = new List<int>(5);
        int pivotRow = 0;
        for (int column = 0; column < 6 && pivotRow < 5; column++)
        {
            int bestRow = pivotRow;
            for (int row = pivotRow + 1; row < 5; row++)
                if (Math.Abs(matrix[row, column]) > Math.Abs(matrix[bestRow, column])) bestRow = row;
            if (Math.Abs(matrix[bestRow, column]) < 1e-10) continue;

            if (bestRow != pivotRow)
                for (int j = 0; j < 6; j++)
                    (matrix[pivotRow, j], matrix[bestRow, j]) = (matrix[bestRow, j], matrix[pivotRow, j]);

            double pivot = matrix[pivotRow, column];
            for (int j = column; j < 6; j++) matrix[pivotRow, j] /= pivot;
            for (int row = 0; row < 5; row++)
            {
                if (row == pivotRow) continue;
                double factor = matrix[row, column];
                for (int j = column; j < 6; j++) matrix[row, j] -= factor * matrix[pivotRow, j];
            }
            pivotColumns.Add(column);
            pivotRow++;
        }
        if (pivotRow != 5) return false;

        int freeColumn = Enumerable.Range(0, 6).FirstOrDefault(column => !pivotColumns.Contains(column), -1);
        if (freeColumn < 0) return false;
        var coefficients = new double[6];
        coefficients[freeColumn] = 1;
        for (int row = 0; row < 5; row++)
            coefficients[pivotColumns[row]] = -matrix[row, freeColumn];

        double a = coefficients[0];
        double b = coefficients[1];
        double c = coefficients[2];
        double d = coefficients[3];
        double e = coefficients[4];
        double f = coefficients[5];
        double qxy = b / 2;
        double determinant = a * c - qxy * qxy;
        if (!double.IsFinite(determinant) || Math.Abs(determinant) < 1e-12) return false;

        double rhsX = -d / 2;
        double rhsY = -e / 2;
        double centerXNormalized = (rhsX * c - qxy * rhsY) / determinant;
        double centerYNormalized = (a * rhsY - qxy * rhsX) / determinant;
        double constantAtCenter = a * centerXNormalized * centerXNormalized
            + b * centerXNormalized * centerYNormalized + c * centerYNormalized * centerYNormalized
            + d * centerXNormalized + e * centerYNormalized + f;
        double k = -constantAtCenter;

        double discriminant = Math.Sqrt(Math.Max(0, (a - c) * (a - c) + b * b));
        double lambdaSmall = (a + c - discriminant) / 2;
        double lambdaLarge = (a + c + discriminant) / 2;
        if (!double.IsFinite(k) || !double.IsFinite(lambdaSmall) || !double.IsFinite(lambdaLarge) ||
            Math.Abs(lambdaSmall) < 1e-12 || Math.Abs(lambdaLarge) < 1e-12 ||
            k / lambdaSmall <= 0 || k / lambdaLarge <= 0)
            return false;

        double radiusForLambdaSmall = normalization * Math.Sqrt(k / lambdaSmall);
        double radiusForLambdaLarge = normalization * Math.Sqrt(k / lambdaLarge);
        angle = 0.5 * Math.Atan2(b, a - c) + Math.PI / 2;
        if (radiusForLambdaSmall >= radiusForLambdaLarge)
        {
            axis1 = radiusForLambdaSmall;
            axis2 = radiusForLambdaLarge;
        }
        else
        {
            axis1 = radiusForLambdaLarge;
            axis2 = radiusForLambdaSmall;
            angle += Math.PI / 2;
        }
        center = new MeasurementPoint(meanX + normalization * centerXNormalized,
            meanY + normalization * centerYNormalized);
        return double.IsFinite(center.X) && double.IsFinite(center.Y) &&
            double.IsFinite(axis1) && double.IsFinite(axis2) && axis1 >= 1 && axis2 >= 1;
    }

    private static bool SegmentsIntersect(MeasurementPoint a, MeasurementPoint b,
        MeasurementPoint c, MeasurementPoint d)
    {
        static double Orientation(MeasurementPoint first, MeasurementPoint second, MeasurementPoint third) =>
            (second.X - first.X) * (third.Y - first.Y) - (second.Y - first.Y) * (third.X - first.X);
        static bool OnSegment(MeasurementPoint first, MeasurementPoint second, MeasurementPoint point, double epsilon) =>
            point.X >= Math.Min(first.X, second.X) - epsilon && point.X <= Math.Max(first.X, second.X) + epsilon &&
            point.Y >= Math.Min(first.Y, second.Y) - epsilon && point.Y <= Math.Max(first.Y, second.Y) + epsilon;

        const double epsilon = 1e-8;
        double o1 = Orientation(a, b, c);
        double o2 = Orientation(a, b, d);
        double o3 = Orientation(c, d, a);
        double o4 = Orientation(c, d, b);
        if (((o1 > epsilon && o2 < -epsilon) || (o1 < -epsilon && o2 > epsilon)) &&
            ((o3 > epsilon && o4 < -epsilon) || (o3 < -epsilon && o4 > epsilon))) return true;
        return Math.Abs(o1) <= epsilon && OnSegment(a, b, c, epsilon) ||
               Math.Abs(o2) <= epsilon && OnSegment(a, b, d, epsilon) ||
               Math.Abs(o3) <= epsilon && OnSegment(c, d, a, epsilon) ||
               Math.Abs(o4) <= epsilon && OnSegment(c, d, b, epsilon);
    }

    private static bool IsFinite(MeasurementPoint point) =>
        double.IsFinite(point.X) && double.IsFinite(point.Y);
}
