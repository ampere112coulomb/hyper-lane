using Android.Graphics;

namespace HyperLane.Android;

internal static class MobileResultBackground
{
    // Match the PC's 120 x 68 blur proxy, but do not magnify that proxy with
    // Android's bilinear bitmap sampling. Area filtering avoids aliasing during
    // reduction; separable bicubic interpolation avoids visible block boundaries.
    internal static Bitmap Create(Bitmap source)
    {
        int[] input = new int[source.Width * source.Height];
        source.GetPixels(input, 0, source.Width, 0, 0, source.Width, source.Height);
        int[] reduced = Resize(input, source.Width, source.Height, 120, 68);
        int[] enlarged = Resize(reduced, 120, 68, 1920, 1080);
        Bitmap result = Bitmap.CreateBitmap(1920, 1080, Bitmap.Config.Argb8888!)!;
        result.SetPixels(enlarged, 0, 1920, 0, 0, 1920, 1080);
        return result;
    }

    private static int[] Resize(int[] source, int width, int height, int targetWidth, int targetHeight)
    {
        int[] horizontal = new int[targetWidth * height], output = new int[targetWidth * targetHeight];
        var xSamples = Samples(width, targetWidth);
        var ySamples = Samples(height, targetHeight);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < targetWidth; x++) horizontal[y * targetWidth + x] = Sample(source, y * width, 1, xSamples[x]);
        for (int y = 0; y < targetHeight; y++)
            for (int x = 0; x < targetWidth; x++) output[y * targetWidth + x] = Sample(horizontal, x, targetWidth, ySamples[y]);
        return output;
    }

    private static (int Index, double Weight)[][] Samples(int source, int target)
    {
        var result = new (int Index, double Weight)[target][];
        double scale = (double)source / target;
        for (int x = 0; x < target; x++)
        {
            var samples = new List<(int, double)>();
            if (scale > 1)
            {
                double left = x * scale, right = (x + 1) * scale;
                for (int i = (int)Math.Floor(left); i < Math.Ceiling(right); i++)
                    samples.Add((Math.Clamp(i, 0, source - 1), (Math.Min(right, i + 1) - Math.Max(left, i)) / scale));
            }
            else
            {
                double center = (x + .5) * scale - .5;
                int first = (int)Math.Floor(center);
                for (int i = first - 1; i <= first + 2; i++) samples.Add((Math.Clamp(i, 0, source - 1), Cubic(center - i)));
            }
            result[x] = samples.ToArray();
        }
        return result;
    }

    private static double Cubic(double distance)
    {
        double x = Math.Abs(distance);
        return x <= 1 ? (1.5 * x - 2.5) * x * x + 1 : x < 2 ? ((-.5 * x + 2.5) * x - 4) * x + 2 : 0;
    }

    private static int Sample(int[] source, int start, int stride, (int Index, double Weight)[] samples)
    {
        double r = 0, g = 0, b = 0;
        foreach (var (index, weight) in samples)
        {
            int pixel = source[start + index * stride];
            r += ((pixel >> 16) & 255) * weight;
            g += ((pixel >> 8) & 255) * weight;
            b += (pixel & 255) * weight;
        }
        return unchecked((int)0xff000000) | (Channel(r) << 16) | (Channel(g) << 8) | Channel(b);
    }
    private static int Channel(double value) => Math.Clamp((int)Math.Round(value), 0, 255);
}
