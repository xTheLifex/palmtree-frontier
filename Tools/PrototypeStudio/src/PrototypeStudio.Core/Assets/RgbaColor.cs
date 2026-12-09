using System.Globalization;

namespace PrototypeStudio.Core.Assets;

public readonly record struct RgbaColor(byte R, byte G, byte B, byte A = 255)
{
    public static readonly RgbaColor White = new(255, 255, 255);
    public static readonly RgbaColor Transparent = new(0, 0, 0, 0);

    public static bool TryParse(string? value, out RgbaColor color)
    {
        color = White;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var text = value.Trim();
        if (text.StartsWith('#'))
            text = text[1..];

        if (text.Length == 3)
        {
            text = string.Concat(text[0], text[0], text[1], text[1], text[2], text[2]);
        }

        if (text.Length == 4)
        {
            text = string.Concat(text[0], text[0], text[1], text[1], text[2], text[2], text[3], text[3]);
        }

        if (text.Length != 6 && text.Length != 8)
            return false;

        if (!uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var packed))
            return false;

        if (text.Length == 6)
        {
            color = new RgbaColor(
                (byte)((packed >> 16) & 0xFF),
                (byte)((packed >> 8) & 0xFF),
                (byte)(packed & 0xFF));
            return true;
        }

        color = new RgbaColor(
            (byte)((packed >> 24) & 0xFF),
            (byte)((packed >> 16) & 0xFF),
            (byte)((packed >> 8) & 0xFF),
            (byte)(packed & 0xFF));
        return true;
    }

    public static RgbaColor Parse(string? value, RgbaColor fallback)
    {
        return TryParse(value, out var color) ? color : fallback;
    }

    public string ToHex(bool includeAlpha = false)
    {
        return includeAlpha
            ? $"#{R:X2}{G:X2}{B:X2}{A:X2}"
            : $"#{R:X2}{G:X2}{B:X2}";
    }

    public RgbaColor WithAlpha(byte alpha) => this with { A = alpha };
}
