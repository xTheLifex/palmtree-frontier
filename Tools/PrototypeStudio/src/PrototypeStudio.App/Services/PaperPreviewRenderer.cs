using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.App.Services;

public sealed class PaperPreviewRenderer
{
    private const string DefaultBackgroundPath = "/Textures/Interface/Paper/paper_background_default.svg.96dpi.png";
    private const string StampRsiPath = "Objects/Misc/bureaucracy.rsi";

    private readonly WorkspaceInfo _workspace;
    private readonly Dictionary<(string Path, RgbaColor Tint), Bitmap?> _bitmapCache = new();
    private readonly Dictionary<(string RsiPath, string State), Bitmap?> _frameCache = new();

    public PaperPreviewRenderer(WorkspaceInfo workspace)
    {
        _workspace = workspace;
    }

    public Control Build(PaperRecord paper, string content)
    {
        var page = new Border
        {
            Width = 510,
            MinHeight = 660,
            Background = BuildPageBackground(paper.Visuals),
            BorderBrush = new SolidColorBrush(Color.Parse("#BDB8A4")),
            BorderThickness = new Thickness(1),
            BoxShadow = new BoxShadows(new BoxShadow
            {
                Blur = 20,
                OffsetY = 6,
                Color = Color.FromArgb(90, 0, 0, 0),
            }),
        };

        var inner = new StackPanel { Spacing = 0 };

        var header = BuildPaperImage(
            paper.Visuals.HeaderImagePath,
            paper.Visuals.HeaderImageModulate,
            paper.Visuals.HeaderMargin);
        if (header != null)
            inner.Children.Add(header);

        var text = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 16,
            LineHeight = 22,
            Foreground = new SolidColorBrush(Color.Parse("#191919")),
            Margin = new Thickness(0, 2, 0, 2),
        };

        if (string.IsNullOrWhiteSpace(content))
        {
            text.Text = "This page intentionally left blank";
            text.Foreground = new SolidColorBrush(Color.Parse("#777777"));
            text.FontStyle = FontStyle.Italic;
        }
        else
        {
            var inlines = new InlineCollection();
            BuildInlines(inlines, content);
            text.Inlines = inlines;
        }

        inner.Children.Add(text);

        var footer = BuildPaperImage(
            paper.Visuals.FooterImagePath,
            paper.Visuals.FooterImageModulate,
            paper.Visuals.FooterMargin);
        if (footer != null)
            inner.Children.Add(footer);

        var contentBorder = new Border
        {
            Background = BuildContentBrush(paper.Visuals),
            Padding = new Thickness(
                paper.Visuals.ContentMargin.Left + 22,
                paper.Visuals.ContentMargin.Top + 18,
                paper.Visuals.ContentMargin.Right + 22,
                paper.Visuals.ContentMargin.Bottom + 18),
            Child = inner,
        };

        var pageGrid = new Grid();
        pageGrid.Children.Add(contentBorder);

        var stamp = BuildStamp(paper.StampState);
        if (stamp != null)
        {
            stamp.HorizontalAlignment = HorizontalAlignment.Right;
            stamp.VerticalAlignment = VerticalAlignment.Bottom;
            stamp.Margin = new Thickness(0, 0, 26, 22);
            pageGrid.Children.Add(stamp);
        }

        page.Child = pageGrid;
        return page;
    }

    private IBrush BuildPageBackground(PaperVisualRecord visuals)
    {
        var fallbackTint = Multiply(new RgbaColor(234, 237, 222), visuals.BackgroundModulate);
        var bitmap = LoadTintedBitmap(
            visuals.BackgroundImagePath,
            DefaultBackgroundPath,
            visuals.BackgroundImagePath == null ? fallbackTint : visuals.BackgroundModulate);

        if (bitmap == null)
            return new SolidColorBrush(ToColor(fallbackTint));

        return new ImageBrush
        {
            Source = bitmap,
            Stretch = Stretch.Fill,
            TileMode = visuals.BackgroundImageTile ? TileMode.Tile : TileMode.None,
        };
    }

    private IBrush? BuildContentBrush(PaperVisualRecord visuals)
    {
        if (string.IsNullOrWhiteSpace(visuals.ContentImagePath))
            return null;

        var bitmap = LoadTintedBitmap(visuals.ContentImagePath, null, visuals.ContentImageModulate);
        if (bitmap == null)
            return null;

        return new ImageBrush
        {
            Source = bitmap,
            Stretch = Stretch.None,
            TileMode = TileMode.Tile,
            DestinationRect = new RelativeRect(
                0,
                0,
                bitmap.PixelSize.Width,
                bitmap.PixelSize.Height,
                RelativeUnit.Absolute),
        };
    }

    private Image? BuildPaperImage(string? path, RgbaColor tint, PaperMargin margin)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        var bitmap = LoadTintedBitmap(path, null, tint);
        if (bitmap == null)
            return null;

        var width = Math.Min(bitmap.PixelSize.Width, 470);
        return new Image
        {
            Source = bitmap,
            Stretch = Stretch.Uniform,
            Width = width,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(margin.Left, margin.Top, margin.Right, margin.Bottom),
        };
    }

    private Image? BuildStamp(string? stampState)
    {
        if (string.IsNullOrWhiteSpace(stampState))
            return null;

        var bitmap = LoadRsiFrame(StampRsiPath, stampState);
        if (bitmap == null)
            return null;

        return new Image
        {
            Source = bitmap,
            Stretch = Stretch.Uniform,
            Width = 104,
            Opacity = 0.9,
        };
    }

    private Bitmap? LoadTintedBitmap(string? path, string? fallbackPath, RgbaColor tint)
    {
        var resolved = ResolveTexturePath(string.IsNullOrWhiteSpace(path) ? fallbackPath : path);
        if (resolved == null)
            return null;

        var key = (resolved, tint);
        if (_bitmapCache.TryGetValue(key, out var cached))
            return cached;

        var image = BitmapPixelIO.Load(resolved);
        if (image == null)
        {
            _bitmapCache[key] = null;
            return null;
        }

        if (tint != RgbaColor.White)
        {
            for (var i = 0; i < image.Pixels.Length; i += 4)
            {
                image.Pixels[i] = (byte)(image.Pixels[i] * tint.B / 255);
                image.Pixels[i + 1] = (byte)(image.Pixels[i + 1] * tint.G / 255);
                image.Pixels[i + 2] = (byte)(image.Pixels[i + 2] * tint.R / 255);
                image.Pixels[i + 3] = (byte)(image.Pixels[i + 3] * tint.A / 255);
            }
        }

        var bitmap = BitmapPixelIO.CreateBitmap(image);
        _bitmapCache[key] = bitmap;
        return bitmap;
    }

    private Bitmap? LoadRsiFrame(string rsiPath, string stateName)
    {
        var key = (rsiPath, stateName);
        if (_frameCache.TryGetValue(key, out var cached))
            return cached;

        var rsi = RsiReader.TryLoad(_workspace, rsiPath);
        var state = rsi?.FindState(stateName);
        if (state == null || !File.Exists(state.PngPath))
        {
            _frameCache[key] = null;
            return null;
        }

        var frame = state.Frames.FirstOrDefault(candidate => candidate.Direction == 0 && candidate.Frame == 0)
                    ?? state.Frames.FirstOrDefault();
        if (frame == null)
        {
            _frameCache[key] = null;
            return null;
        }

        var source = BitmapPixelIO.Load(state.PngPath);
        if (source == null)
        {
            _frameCache[key] = null;
            return null;
        }

        var width = Math.Min(state.MetadataSizeX, source.Width - frame.X);
        var height = Math.Min(state.MetadataSizeY, source.Height - frame.Y);
        if (width <= 0 || height <= 0)
        {
            _frameCache[key] = null;
            return null;
        }

        var cropped = new PixelImage(width, height, new byte[width * height * 4]);
        for (var y = 0; y < height; y++)
        {
            var sourceRow = ((frame.Y + y) * source.Width + frame.X) * 4;
            var targetRow = y * width * 4;
            Array.Copy(source.Pixels, sourceRow, cropped.Pixels, targetRow, width * 4);
        }

        var bitmap = BitmapPixelIO.CreateBitmap(cropped);
        _frameCache[key] = bitmap;
        return bitmap;
    }

    private string? ResolveTexturePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        var relative = path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var direct = Path.Combine(_workspace.RootPath, relative);
        if (File.Exists(direct))
            return direct;

        var underTextures = Path.Combine(_workspace.TexturesPath, relative);
        return File.Exists(underTextures) ? underTextures : null;
    }

    private static RgbaColor Multiply(RgbaColor left, RgbaColor right)
    {
        return new RgbaColor(
            (byte)(left.R * right.R / 255),
            (byte)(left.G * right.G / 255),
            (byte)(left.B * right.B / 255),
            (byte)(left.A * right.A / 255));
    }

    private static Color ToColor(RgbaColor color) => Color.FromArgb(color.A, color.R, color.G, color.B);

    private sealed class InlineParseState
    {
        public InlineParseState(InlineCollection root)
        {
            Root = root;
            Active = root;
        }

        public InlineCollection Root { get; }
        public InlineCollection Active { get; set; }
        public Stack<(string Tag, Span Span, InlineCollection Parent)> Stack { get; } = new();
    }

    private static void BuildInlines(InlineCollection target, string content)
    {
        var state = new InlineParseState(target);
        var text = new System.Text.StringBuilder();

        void FlushText()
        {
            if (text.Length == 0)
                return;

            AddText(state.Active, text.ToString());
            text.Clear();
        }

        for (var i = 0; i < content.Length; i++)
        {
            var character = content[i];
            if (character == '\\' && i + 1 < content.Length && "\\[]/".Contains(content[i + 1]))
            {
                text.Append(content[i + 1]);
                i++;
                continue;
            }

            if (character == '[')
            {
                var end = content.IndexOf(']', i + 1);
                if (end > i)
                {
                    var tag = content[(i + 1)..end];
                    FlushText();
                    if (HandleTag(tag, state, AddText))
                    {
                        i = end;
                        continue;
                    }
                }
            }

            if (character == '\r')
                continue;

            text.Append(character);
        }

        FlushText();
    }

    private static bool HandleTag(
        string rawTag,
        InlineParseState state,
        Action<InlineCollection, string> addText)
    {
        var tag = rawTag.Trim();
        if (tag.Length == 0)
            return false;

        if (tag[0] == '/')
        {
            var close = tag[1..].Trim().ToLowerInvariant();
            while (state.Stack.Count > 0)
            {
                var top = state.Stack.Pop();
                state.Active = top.Parent;
                if (top.Tag == close)
                    break;
            }

            return true;
        }

        var selfClosing = tag.EndsWith('/');
        if (selfClosing)
            tag = tag[..^1].TrimEnd();

        var separator = tag.IndexOf('=');
        var name = (separator >= 0 ? tag[..separator] : tag).Trim().ToLowerInvariant();
        var value = separator >= 0 ? tag[(separator + 1)..].Trim() : string.Empty;

        switch (name)
        {
            case "bold":
                return selfClosing || Push(new Bold());
            case "italic":
                return selfClosing || Push(new Italic());
            case "bolditalic":
                return selfClosing || Push(new Span { FontWeight = FontWeight.Bold, FontStyle = FontStyle.Italic });
            case "head":
            {
                if (selfClosing)
                    return true;

                var level = int.TryParse(value, out var parsed) ? Math.Clamp(parsed, 1, 3) : 2;
                var size = (int)Math.Ceiling(16 * 2 / Math.Sqrt(level));
                return Push(new Span { FontSize = size, FontWeight = FontWeight.Bold });
            }
            case "color":
                if (selfClosing)
                    return true;
                return Push(new Span { Foreground = new SolidColorBrush(ToColor(ParseColor(value))) });
            case "mono":
                return selfClosing || Push(new Span { FontFamily = new FontFamily("monospace") });
            case "bullet":
                addText(state.Active, " · ");
                return true;
            case "form":
                AddPlaceholder(state.Active, "________");
                return true;
            case "signature":
                AddPlaceholder(state.Active, "__________");
                return true;
            case "check":
                AddPlaceholder(state.Active, "☐");
                return true;
            case "br":
                state.Active.Add(new LineBreak());
                return true;
            default:
                return true;
        }

        bool Push(Span span)
        {
            state.Active.Add(span);
            state.Stack.Push((name, span, state.Active));
            state.Active = span.Inlines;
            return true;
        }
    }

    private static RgbaColor ParseColor(string value)
    {
        if (RgbaColor.TryParse(value, out var color))
            return color;

        if (string.IsNullOrWhiteSpace(value))
            return new RgbaColor(200, 200, 200);

        return value.Trim().ToLowerInvariant() switch
        {
            "darkred" => new RgbaColor(139, 0, 0),
            "green" => new RgbaColor(0, 128, 0),
            "orange" => new RgbaColor(255, 165, 0),
            "red" => new RgbaColor(255, 0, 0),
            "black" => new RgbaColor(0, 0, 0),
            "white" => new RgbaColor(255, 255, 255),
            "gray" or "grey" => new RgbaColor(128, 128, 128),
            "yellow" => new RgbaColor(255, 255, 0),
            "blue" => new RgbaColor(0, 0, 255),
            "purple" => new RgbaColor(128, 0, 128),
            "brown" => new RgbaColor(165, 42, 42),
            "cyan" => new RgbaColor(0, 255, 255),
            "magenta" => new RgbaColor(255, 0, 255),
            "lime" => new RgbaColor(0, 255, 0),
            "navy" => new RgbaColor(0, 0, 128),
            "olive" => new RgbaColor(128, 128, 0),
            "pink" => new RgbaColor(255, 192, 203),
            "silver" => new RgbaColor(192, 192, 192),
            "teal" => new RgbaColor(0, 128, 128),
            "maroon" => new RgbaColor(128, 0, 0),
            _ => new RgbaColor(0, 0, 0),
        };
    }

    private static void AddPlaceholder(InlineCollection target, string text)
    {
        target.Add(new Run(text)
        {
            Foreground = new SolidColorBrush(Color.Parse("#6B6B6B")),
        });
    }

    private static void AddText(InlineCollection target, string text)
    {
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length > 0)
                target.Add(new Run(lines[i]));
            if (i < lines.Length - 1)
                target.Add(new LineBreak());
        }
    }
}
