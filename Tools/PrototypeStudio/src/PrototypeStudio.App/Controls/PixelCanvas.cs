using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace PrototypeStudio.App.Controls;

public sealed class PixelPaintEventArgs : EventArgs
{
    public PixelPaintEventArgs(int x, int y, bool erase)
    {
        X = x;
        Y = y;
        Erase = erase;
    }

    public int X { get; }
    public int Y { get; }
    public bool Erase { get; }
}

public sealed class PixelCanvas : Control
{
    public static readonly StyledProperty<IImage?> BitmapProperty =
        AvaloniaProperty.Register<PixelCanvas, IImage?>(nameof(Bitmap));

    public static readonly StyledProperty<int> ScaleProperty =
        AvaloniaProperty.Register<PixelCanvas, int>(nameof(Scale), 12);

    private static readonly IBrush CheckerA = new SolidColorBrush(Color.Parse("#14171F"));
    private static readonly IBrush CheckerB = new SolidColorBrush(Color.Parse("#1B1F29"));
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.Parse("#22FFFFFF")), 0.5);
    private bool _painting;

    static PixelCanvas()
    {
        AffectsRender<PixelCanvas>(BitmapProperty, ScaleProperty);
        FocusableProperty.OverrideDefaultValue<PixelCanvas>(true);
    }

    public PixelCanvas()
    {
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
    }

    public IImage? Bitmap
    {
        get => GetValue(BitmapProperty);
        set => SetValue(BitmapProperty, value);
    }

    public int Scale
    {
        get => GetValue(ScaleProperty);
        set => SetValue(ScaleProperty, value);
    }

    public event EventHandler<PixelPaintEventArgs>? PixelPainted;

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = Bitmap?.Size ?? new Size(32, 32);
        return new Size(Math.Max(1, size.Width) * Scale, Math.Max(1, size.Height) * Scale);
    }

    public override void Render(DrawingContext context)
    {
        var size = Bitmap?.Size ?? new Size(32, 32);
        var width = Math.Max(1, (int)size.Width);
        var height = Math.Max(1, (int)size.Height);
        var pixelSize = Scale;
        var totalWidth = width * pixelSize;
        var totalHeight = height * pixelSize;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                context.FillRectangle(
                    (x + y) % 2 == 0 ? CheckerA : CheckerB,
                    new Rect(x * pixelSize, y * pixelSize, pixelSize, pixelSize));
            }
        }

        if (Bitmap != null)
        {
            context.DrawImage(Bitmap, new Rect(0, 0, totalWidth, totalHeight),
                new Rect(0, 0, width, height));
        }

        if (pixelSize >= 8)
        {
            for (var x = 1; x < width; x++)
                context.DrawLine(GridPen, new Point(x * pixelSize, 0), new Point(x * pixelSize, totalHeight));
            for (var y = 1; y < height; y++)
                context.DrawLine(GridPen, new Point(0, y * pixelSize), new Point(totalWidth, y * pixelSize));
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed && !point.Properties.IsRightButtonPressed)
            return;

        _painting = true;
        e.Pointer.Capture(this);
        Paint(point.Position, point.Properties.IsRightButtonPressed);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_painting)
            return;

        var point = e.GetCurrentPoint(this);
        Paint(point.Position, point.Properties.IsRightButtonPressed);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _painting = false;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void Paint(Point point, bool erase)
    {
        var x = (int)(point.X / Scale);
        var y = (int)(point.Y / Scale);
        var size = Bitmap?.Size ?? new Size(32, 32);
        if (x < 0 || y < 0 || x >= (int)size.Width || y >= (int)size.Height)
            return;

        PixelPainted?.Invoke(this, new PixelPaintEventArgs(x, y, erase));
    }
}
