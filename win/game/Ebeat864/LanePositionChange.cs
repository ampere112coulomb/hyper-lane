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
        x.Clear(); y.Clear();
        double[] fromX = new double[x.Length], fromY = new double[y.Length];
        LanePositionChange? active = null;
        foreach (LanePositionChange change in changes)
        {
            if (change.Beat > beat) break;
            Advance(active, fromX, fromY, x, y, change.Beat);
            x.CopyTo(fromX); y.CopyTo(fromY);
            active = change;
        }
        Advance(active, fromX, fromY, x, y, beat);
    }

    private static void Advance(LanePositionChange? active, double[] fromX, double[] fromY, Span<double> x, Span<double> y, double beat)
    {
        if (active is not LanePositionChange change) return;
        double progress = change.Duration > 0 ? Math.Clamp((beat - change.Beat) / change.Duration, 0, 1) : 1;
        progress = change.Easing?.Apply(progress) ?? (change.Motion switch
        {
            "EASE_IN" => progress * progress * progress,
            "EASE_OUT" => 1 - Math.Pow(1 - progress, 3),
            _ => progress
        });
        for (int lane = 0; lane < x.Length; lane++)
        {
            x[lane] = fromX[lane] + (change.X[lane] - fromX[lane]) * progress;
            y[lane] = fromY[lane] + (change.Y[lane] - fromY[lane]) * progress;
        }
    }
}
