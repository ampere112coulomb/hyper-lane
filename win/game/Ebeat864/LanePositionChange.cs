using System;
using System.Collections.Generic;
using System.Globalization;

namespace HyperLane;

internal readonly record struct LanePositionChange(double Beat, double[] X, double[] Y, double Duration, string Motion, EasingCurve? Easing = null);

internal static class LanePositionMotion
{
    internal static bool TryParse(double beat, string raw, int lanes, EasingCurve? easing, out LanePositionChange change)
    {
        change = default;
        string[] parts = raw.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length != 3 || lanes < 1 || lanes > 12 || !double.IsFinite(beat) || beat < 0 ||
            !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double duration) ||
            !double.IsFinite(duration) || duration < 0 || duration > 32) return false;
        string motion = parts[2].ToUpperInvariant();
        if (motion is not ("RAMP" or "EASE_IN" or "EASE_OUT")) return false;
        string[] values = parts[0].Split(';', StringSplitOptions.TrimEntries);
        if (values.Length != lanes) return false;
        double[] x = new double[lanes], y = new double[lanes];
        for (int lane = 0; lane < lanes; lane++)
        {
            if (values[lane] == "_") { x[lane] = double.NaN; continue; }
            string[] pair = values[lane].Split(':', StringSplitOptions.TrimEntries);
            if (pair.Length != 2 ||
                !double.TryParse(pair[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x[lane]) ||
                !double.TryParse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y[lane]) ||
                !double.IsFinite(x[lane]) || !double.IsFinite(y[lane]) ||
                Math.Abs(x[lane]) > 10 || Math.Abs(y[lane]) > 10) return false;
        }
        change = new(beat, x, y, duration, motion, easing);
        return true;
    }

    internal static void Evaluate(List<LanePositionChange> changes, double beat, Span<double> x, Span<double> y)
    {
        for (int lane = 0; lane < x.Length; lane++)
        {
            double fromX = 0, fromY = 0;
            LanePositionChange? active = null;
            foreach (var next in changes)
            {
                if (next.Beat > beat) break;
                if (lane >= next.X.Length || double.IsNaN(next.X[lane])) continue;
                Advance(active, lane, next.Beat, ref fromX, ref fromY);
                active = next;
            }
            Advance(active, lane, beat, ref fromX, ref fromY);
            x[lane] = fromX;
            y[lane] = fromY;
        }
    }

    private static void Advance(LanePositionChange? active, int lane, double beat, ref double x, ref double y)
    {
        if (active is not LanePositionChange change) return;
        double t = change.Duration > 0 ? Math.Clamp((beat-change.Beat)/change.Duration, 0, 1) : 1;
        t = change.Easing?.Apply(t) ?? (change.Motion switch {
            "EASE_IN" => t*t*t, "EASE_OUT" => 1-Math.Pow(1-t,3), _ => t
        });
        x += (change.X[lane]-x)*t;
        y += (change.Y[lane]-y)*t;
    }
}
