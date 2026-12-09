using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.App.Services;

public sealed class MarkingPreviewRenderer : IDisposable
{
    private readonly WorkspaceInfo _workspace;
    private readonly Dictionary<string, PixelImage?> _cache = new(StringComparer.Ordinal);

    public MarkingPreviewRenderer(WorkspaceInfo workspace)
    {
        _workspace = workspace;
    }

    public Bitmap? Render(MarkingPreviewPlan plan, int direction)
    {
        var width = plan.Width;
        var height = plan.Height;
        var canvas = new byte[width * height * 4];

        foreach (var layer in plan.Layers)
        {
            var rsi = RsiReader.TryLoad(_workspace, layer.RsiPath);
            var state = rsi?.FindState(layer.State);
            if (rsi == null || state == null || !File.Exists(state.PngPath))
                continue;

            var frame = state.Frames.FirstOrDefault(candidate =>
                            candidate.Direction == direction && candidate.Frame == 0)
                        ?? state.Frames.FirstOrDefault(candidate => candidate.Frame == 0)
                        ?? state.Frames.FirstOrDefault();

            if (frame == null)
                continue;

            var image = BitmapPixelIO.Load(state.PngPath);
            if (image == null)
                continue;

            var tint = layer.Tint;
            for (var y = 0; y < state.MetadataSizeY && y < height; y++)
            {
                for (var x = 0; x < state.MetadataSizeX && x < width; x++)
                {
                    var sourceX = frame.X + x;
                    var sourceY = frame.Y + y;
                    if (sourceX < 0 || sourceY < 0 || sourceX >= image.Width || sourceY >= image.Height)
                        continue;

                    var sourceIndex = (sourceY * image.Width + sourceX) * 4;
                    var destinationIndex = (y * width + x) * 4;

                    var b = image.Pixels[sourceIndex];
                    var g = image.Pixels[sourceIndex + 1];
                    var r = image.Pixels[sourceIndex + 2];
                    var a = image.Pixels[sourceIndex + 3];

                    if (a == 0)
                        continue;

                    if (tint is { } color)
                    {
                        r = (byte)(r * color.R / 255);
                        g = (byte)(g * color.G / 255);
                        b = (byte)(b * color.B / 255);
                        a = (byte)(a * color.A / 255);
                    }

                    a = (byte)(a * layer.Alpha);
                    if (a == 0)
                        continue;

                    Blend(canvas, destinationIndex, b, g, r, a);
                }
            }
        }

        var bitmap = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Unpremul);

        using (var framebuffer = bitmap.Lock())
        {
            Marshal.Copy(canvas, 0, framebuffer.Address, canvas.Length);
        }

        return bitmap;
    }

    private static void Blend(byte[] canvas, int index, byte b, byte g, byte r, byte a)
    {
        var sourceAlpha = a / 255f;
        var destinationAlpha = canvas[index + 3] / 255f;
        var inverse = 1f - sourceAlpha;
        var outputAlpha = sourceAlpha + destinationAlpha * inverse;
        if (outputAlpha <= 0f)
            return;

        canvas[index] = (byte)Math.Clamp(
            (b * sourceAlpha + canvas[index] * destinationAlpha * inverse) / outputAlpha, 0, 255);
        canvas[index + 1] = (byte)Math.Clamp(
            (g * sourceAlpha + canvas[index + 1] * destinationAlpha * inverse) / outputAlpha, 0, 255);
        canvas[index + 2] = (byte)Math.Clamp(
            (r * sourceAlpha + canvas[index + 2] * destinationAlpha * inverse) / outputAlpha, 0, 255);
        canvas[index + 3] = (byte)Math.Clamp(outputAlpha * 255, 0, 255);
    }

    public void ClearCache() => _cache.Clear();

    public void Dispose()
    {
        _cache.Clear();
    }

}
