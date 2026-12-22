using System;
using System.Windows;
using System.Windows.Media;

namespace WinSmoothPro.Services;

public static class RingGeometryHelper
{
    public static Geometry CreateArc(double percent, double radius = 34.0, double center = 42.0)
    {
        if (double.IsNaN(percent) || percent <= 0.0)
        {
            return Geometry.Empty;
        }

        // Cap just below 100% so start and end points never collapse on a full circle.
        double clamped = Math.Min(percent, 99.95);
        double sweepRadians = (clamped / 100.0) * (2.0 * Math.PI);
        double endAngle = -Math.PI / 2.0 + sweepRadians;

        var startPoint = new Point(center, center - radius);
        var endPoint = new Point(
            center + (radius * Math.Cos(endAngle)),
            center + (radius * Math.Sin(endAngle)));

        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            ctx.BeginFigure(startPoint, isFilled: false, isClosed: false);
            ctx.ArcTo(
                endPoint,
                new Size(radius, radius),
                rotationAngle: 0.0,
                isLargeArc: clamped > 50.0,
                SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: false);
        }

        geometry.Freeze();
        return geometry;
    }
}
