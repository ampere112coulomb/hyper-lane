using System;
using System.Collections.Generic;
using System.Globalization;

namespace HyperLane;

internal readonly record struct JudgementLineChange(double Beat, double[] Positions, double Duration, bool Ramp, string Motion = "RAMP", EasingCurve? Easing = null);

internal static class JudgementLineMotion
{
	internal static bool TryParse(double beat, string value, out JudgementLineChange change)
	{
		change = default;
		string[] parts = value.Split(',', StringSplitOptions.TrimEntries);
		if (parts.Length != 3 || !double.IsFinite(beat) || beat < 0 ||
			!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double duration) ||
			!double.IsFinite(duration) || duration < 0 ||
			(!parts[2].Equals("RAMP", StringComparison.OrdinalIgnoreCase) && !parts[2].Equals("INSTANT", StringComparison.OrdinalIgnoreCase) &&
			 !parts[2].Equals("EASE_OUT", StringComparison.OrdinalIgnoreCase) && !parts[2].Equals("EASE_IN", StringComparison.OrdinalIgnoreCase))) return false;
		string[] values = parts[0].Split(';', StringSplitOptions.TrimEntries);
		if (values.Length is < 1 or > 12) return false;
		double[] positions = new double[values.Length];
		for (int lane = 0; lane < values.Length; lane++)
		{
			if (values[lane] == "_") { positions[lane] = double.NaN; continue; }
			if (!double.TryParse(values[lane], NumberStyles.Float, CultureInfo.InvariantCulture, out double position) ||
				!double.IsFinite(position) || position < 0 || position > 100) return false;
			positions[lane] = position;
		}
		change = new(beat, positions, duration, !parts[2].Equals("INSTANT", StringComparison.OrdinalIgnoreCase), parts[2].ToUpperInvariant());
		return true;
	}

	// Evaluate from chart time so seek, retry, autoplay and recorded video agree.
	internal static void Evaluate(List<JudgementLineChange> changes, double beat, Span<double> positions)
	{
        for (int lane = 0; lane < positions.Length; lane++)
        {
            double from = 0;
            JudgementLineChange? active = null;
            foreach (var next in changes)
            {
                if (next.Beat > beat) break;
                if (lane < next.Positions.Length && double.IsNaN(next.Positions[lane])) continue;
                from = ValueAt(active, lane, from, next.Beat);
                active = next;
            }
            positions[lane] = ValueAt(active, lane, from, beat);
        }
    }

    private static double ValueAt(JudgementLineChange? active, int lane, double from, double beat)
    {
        if (active is not JudgementLineChange change) return from;
        double target = lane < change.Positions.Length ? change.Positions[lane] : 0;
        if (!change.Ramp) return beat < change.Beat+change.Duration ? target : 0;
        double t = change.Duration > 0 ? Math.Clamp((beat-change.Beat)/change.Duration,0,1) : 1;
        t = change.Easing?.Apply(t) ?? (change.Motion switch {
            "EASE_IN" => t*t*t, "EASE_OUT" => 1-Math.Pow(1-t,3), _ => t
        });
        return from+(target-from)*t;
    }
}
