using System;
using System.Globalization;

namespace HyperLane;

// Chart-local cubic Bezier. The preset name is editor-only, so deleting a preset
// cannot change an already saved chart.
internal readonly record struct EasingCurve(double X1, double Y1, double X2, double Y2, double[]? Points = null)
{
    internal static EasingCurve? Extract(ref string value)
    {
        int pointsMarker = value.LastIndexOf("|P:", StringComparison.Ordinal);
        if (pointsMarker >= 0)
        {
            string[] pieces = value[(pointsMarker + 3)..].Split(':');
            if (pieces.Length is < 4 or > 64 || pieces.Length % 2 != 0) return null;
            double[] points = new double[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
                if (!double.TryParse(pieces[i], NumberStyles.Float, CultureInfo.InvariantCulture, out points[i]) ||
                    !double.IsFinite(points[i]) || points[i] < 0 || points[i] > 1) return null;
            if (points[0] != 0 || points[1] != 0 || points[^2] != 1 || points[^1] != 1) return null;
            for (int i = 2; i < points.Length; i += 2)
                if (points[i] <= points[i - 2]) return null;
            value = value[..pointsMarker];
            return new EasingCurve(0, 0, 1, 1, points);
        }
        int marker = value.LastIndexOf("|E:", StringComparison.Ordinal);
        if (marker < 0) return null;
        string[] parts = value[(marker + 3)..].Split(':');
        if (parts.Length != 4) return null;
        double[] n = new double[4];
        for (int i = 0; i < 4; i++)
            if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]) || !double.IsFinite(n[i])) return null;
        if (n[0] is < 0 or > 1 || n[2] is < 0 or > 1 || n[1] is < -2 or > 2 || n[3] is < -2 or > 2) return null;
        value = value[..marker];
        return new EasingCurve(n[0], n[1], n[2], n[3]);
    }

    internal double Apply(double progress)
    {
        progress = Math.Clamp(progress, 0, 1);
        if (progress is 0 or 1) return progress;
        if (Points is { Length: >= 4 } points)
        {
            int i = 2;
            while (i < points.Length - 2 && points[i] < progress) i += 2;
            double ax = points[i - 2], ay = points[i - 1], bx = points[i], by = points[i + 1];
            double span = bx - ax, t = (progress - ax) / span;
            int previous = Math.Max(0, i - 4), next = Math.Min(points.Length - 2, i + 2);
            double m0 = (by - points[previous + 1]) / (bx - points[previous]);
            double m1 = (points[next + 1] - ay) / (points[next] - ax);
            double y = (2 * t * t * t - 3 * t * t + 1) * ay + (t * t * t - 2 * t * t + t) * span * m0 +
                       (-2 * t * t * t + 3 * t * t) * by + (t * t * t - t * t) * span * m1;
            return Math.Clamp(y, Math.Min(ay, by), Math.Max(ay, by));
        }
        double low = 0, high = 1;
        for (int i = 0; i < 24; i++)
        {
            double mid = (low + high) * .5;
            double x = Bezier(mid, X1, X2);
            if (x < progress) low = mid; else high = mid;
        }
        return Bezier((low + high) * .5, Y1, Y2);
    }

    private static double Bezier(double t, double a, double b)
    {
        double inv = 1 - t;
        return 3 * inv * inv * t * a + 3 * inv * t * t * b + t * t * t;
    }
}
