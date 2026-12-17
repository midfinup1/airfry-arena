namespace AirFryArena.Simulation;

public readonly record struct RgbColor(byte R, byte G, byte B)
{
    public float RNormalized => R / 255f;
    public float GNormalized => G / 255f;
    public float BNormalized => B / 255f;

    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";

    public static RgbColor Lerp(RgbColor from, RgbColor to, double t)
    {
        if (!double.IsFinite(t))
        {
            throw new ArgumentOutOfRangeException(
                nameof(t),
                "Коэффициент смешивания должен быть конечным числом.");
        }

        var clamped = Math.Clamp(t, 0.0, 1.0);
        var r = (byte)Math.Round(from.R + (to.R - from.R) * clamped);
        var g = (byte)Math.Round(from.G + (to.G - from.G) * clamped);
        var b = (byte)Math.Round(from.B + (to.B - from.B) * clamped);
        return new RgbColor(r, g, b);
    }
}