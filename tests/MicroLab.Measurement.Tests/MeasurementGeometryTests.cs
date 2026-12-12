using MicroLab.Measurement;

namespace MicroLab.Measurement.Tests;

public sealed class MeasurementGeometryTests
{
    [Fact]
    public void PolylineLength_SumsDistancesBetweenConsecutiveVertices()
    {
        MeasurementPoint[] points = [new(0, 0), new(3, 4), new(6, 8)];

        Assert.Equal(10, MeasurementGeometry.PolylineLength(points), precision: 10);
    }

    [Fact]
    public void SimplePolygonArea_ReturnsSquareAreaAndRejectsSelfIntersection()
    {
        MeasurementPoint[] square = [new(0, 0), new(4, 0), new(4, 3), new(0, 3)];
        MeasurementPoint[] bowTie = [new(0, 0), new(4, 4), new(0, 4), new(4, 0)];

        Assert.True(MeasurementGeometry.TryCalculateSimplePolygonArea(square, out double area));
        Assert.Equal(12, area, precision: 10);
        Assert.False(MeasurementGeometry.TryCalculateSimplePolygonArea(bowTie, out _));
    }

    [Fact]
    public void Circumcircle_FitsThreePointsAndRejectsCollinearPoints()
    {
        Assert.True(MeasurementGeometry.TryCircumcircle(
            new MeasurementPoint(1, 0), new MeasurementPoint(0, 1), new MeasurementPoint(-1, 0),
            out MeasurementPoint center, out double radius));
        Assert.Equal(0, center.X, precision: 10);
        Assert.Equal(0, center.Y, precision: 10);
        Assert.Equal(1, radius, precision: 10);

        Assert.False(MeasurementGeometry.TryCircumcircle(
            new MeasurementPoint(0, 0), new MeasurementPoint(1, 1), new MeasurementPoint(2, 2),
            out _, out _));
    }

    [Fact]
    public void FitEllipse_UsesAllFiveContourPoints()
    {
        const double cx = 50;
        const double cy = 60;
        const double a = 30;
        const double b = 12;
        const double angle = 0.4;
        double[] parameters = [0.1, 1.2, 2.4, 3.7, 5.1];
        MeasurementPoint[] points = parameters.Select(t => new MeasurementPoint(
            cx + a * Math.Cos(t) * Math.Cos(angle) - b * Math.Sin(t) * Math.Sin(angle),
            cy + a * Math.Cos(t) * Math.Sin(angle) + b * Math.Sin(t) * Math.Cos(angle))).ToArray();

        Assert.True(MeasurementGeometry.TryFitEllipse(points, out MeasurementPoint center,
            out double axis1, out double axis2, out _));
        Assert.Equal(cx, center.X, precision: 6);
        Assert.Equal(cy, center.Y, precision: 6);
        Assert.Equal(a, axis1, precision: 6);
        Assert.Equal(b, axis2, precision: 6);
    }
}
