using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace PrototypeStudio.App.Services;

public sealed record PixelImage(int Width, int Height, byte[] Pixels);

public static class BitmapPixelIO
{
    public static PixelImage? Load(string path)
    {
        try
        {
            using var source = new Bitmap(path);
            var size = source.PixelSize;
            var pixels = new byte[size.Width * size.Height * 4];

            using var target = new WriteableBitmap(
                size,
                new Vector(96, 96),
                PixelFormat.Bgra8888,
                AlphaFormat.Unpremul);

            using (var framebuffer = target.Lock())
            {
                source.CopyPixels(framebuffer, AlphaFormat.Unpremul);
                Marshal.Copy(framebuffer.Address, pixels, 0, pixels.Length);
            }

            return new PixelImage(size.Width, size.Height, pixels);
        }
        catch
        {
            return null;
        }
    }

    public static WriteableBitmap? CreateBitmap(PixelImage image)
    {
        try
        {
            var bitmap = new WriteableBitmap(
                new PixelSize(image.Width, image.Height),
                new Vector(96, 96),
                PixelFormat.Bgra8888,
                AlphaFormat.Unpremul);

            using (var framebuffer = bitmap.Lock())
            {
                Marshal.Copy(image.Pixels, 0, framebuffer.Address, image.Pixels.Length);
            }

            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    public static bool Save(string path, PixelImage image)
    {
        try
        {
            var handle = GCHandle.Alloc(image.Pixels, GCHandleType.Pinned);
            try
            {
                using var bitmap = new WriteableBitmap(
                    PixelFormat.Bgra8888,
                    AlphaFormat.Unpremul,
                    handle.AddrOfPinnedObject(),
                    new PixelSize(image.Width, image.Height),
                    new Vector(96, 96),
                    image.Width * 4);
                bitmap.Save(path);
            }
            finally
            {
                handle.Free();
            }

            return true;
        }
        catch
        {
            return false;
        }
    }
}
