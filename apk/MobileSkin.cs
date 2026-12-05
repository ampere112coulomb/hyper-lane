using System.Text.Json;
using Android.Content;
using Android.Graphics;

namespace HyperLane.Android;

internal sealed class MobileSkin : IDisposable
{
    private readonly Dictionary<string, Bitmap> sprites = new(StringComparer.OrdinalIgnoreCase);
    private readonly Paint paint = new(PaintFlags.AntiAlias | PaintFlags.FilterBitmap);

    private MobileSkin() { }

    public static MobileSkin? Load(Context context)
    {
        try
        {
            using var bitmapStream = context.Assets!.Open("skin/atlas.png");
            using Bitmap? bitmap = BitmapFactory.DecodeStream(bitmapStream);
            if (bitmap is null) return null;
            var skin = new MobileSkin();
            using var jsonStream = context.Assets.Open("skin/skin.json");
            using var json = JsonDocument.Parse(jsonStream);
            foreach (JsonProperty property in json.RootElement.GetProperty("sprites").EnumerateObject())
            {
                int[] values = property.Value.EnumerateArray().Select(element => element.GetInt32()).ToArray();
                if (values.Length != 4 || values[2] <= 0 || values[3] <= 0) continue;
                if (values[0] < 0 || values[1] < 0 || values[0] + values[2] > bitmap.Width ||
                    values[1] + values[3] > bitmap.Height) continue;
                skin.sprites[property.Name] = Bitmap.CreateBitmap(bitmap, values[0], values[1], values[2], values[3]);
            }
            return skin;
        }
        catch { return null; }
    }

    // Quad point order: top-left, top-right, bottom-right, bottom-left.
    public bool DrawQuad(Canvas canvas, string sprite, ReadOnlySpan<float> quad)
    {
        if (!sprites.TryGetValue(sprite, out Bitmap? source) || quad.Length != 8) return false;
        float[] sourcePoints =
        [.5f, .5f, source.Width - .5f, .5f,
         source.Width - .5f, source.Height - .5f, .5f, source.Height - .5f];
        float[] destination = quad.ToArray();
        using var transform = new Matrix();
        if (!transform.SetPolyToPoly(sourcePoints, 0, destination, 0, 4)) return false;
        int save = canvas.Save();
        canvas.Concat(transform);
        canvas.DrawBitmap(source, 0, 0, paint);
        canvas.RestoreToCount(save);
        return true;
    }

    public bool DrawWorldQuad(Canvas canvas, string sprite, ReadOnlySpan<float> quad, bool strip, string? tint)
    {
        using var filter = tint is null ? null : new PorterDuffColorFilter(Color.ParseColor(tint), PorterDuff.Mode.Multiply!);
        paint.SetColorFilter(filter);
        try
        {
            if (!strip) return DrawQuad(canvas, sprite, quad);
            string[] names = [sprite + "Left", sprite + "Center", sprite + "Right"];
            if (quad.Length != 8 || names.Any(name => !sprites.ContainsKey(name))) return false;
            float[] cuts = [0, .18f, .82f, 1];
            for (int i = 0; i < 3; i++)
            {
                float a = cuts[i], b = cuts[i + 1];
                DrawQuad(canvas, names[i], [
                    quad[0] + (quad[2] - quad[0]) * a, quad[1] + (quad[3] - quad[1]) * a,
                    quad[0] + (quad[2] - quad[0]) * b, quad[1] + (quad[3] - quad[1]) * b,
                    quad[6] + (quad[4] - quad[6]) * b, quad[7] + (quad[5] - quad[7]) * b,
                    quad[6] + (quad[4] - quad[6]) * a, quad[7] + (quad[5] - quad[7]) * a]);
            }
            return true;
        }
        finally { paint.SetColorFilter(null); }
    }

    public bool DrawStrip(Canvas canvas, string prefix, float farX0, float farX1, float farY,
        float nearX0, float nearX1, float nearY)
    {
        if (!sprites.ContainsKey(prefix + "Left") || !sprites.ContainsKey(prefix + "Center") ||
            !sprites.ContainsKey(prefix + "Right")) return false;
        float[] fractions = [0, .18f, .82f, 1];
        string[] names = [prefix + "Left", prefix + "Center", prefix + "Right"];
        for (int i = 0; i < 3; i++)
        {
            float a = fractions[i], b = fractions[i + 1];
            DrawQuad(canvas, names[i],
            [farX0 + (farX1 - farX0) * a, farY,
             farX0 + (farX1 - farX0) * b, farY,
             nearX0 + (nearX1 - nearX0) * b, nearY,
             nearX0 + (nearX1 - nearX0) * a, nearY]);
        }
        return true;
    }

    public void Dispose()
    {
        paint.Dispose();
        foreach (Bitmap sprite in sprites.Values) sprite.Dispose();
    }
}
