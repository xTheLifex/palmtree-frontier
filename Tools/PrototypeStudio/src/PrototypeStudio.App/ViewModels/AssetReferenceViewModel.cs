using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.App.ViewModels;

public sealed class AssetReferenceViewModel : ObservableObject, IDisposable
{
    private Bitmap? _sourceBitmap;
    private IImage? _preview;
    private string? _previewError;

    public AssetReferenceViewModel(WorkspaceInfo workspace, SpriteReference reference)
    {
        Reference = reference;
        LoadPreview(workspace);
    }

    public SpriteReference Reference { get; }

    public string Origin => Reference.Origin;
    public string State => Reference.State;
    public string RsiPath => Reference.RsiPath ?? "(none)";
    public string PngPath => Reference.PngPath ?? "(missing)";
    public string Status => Reference.Status + (Reference.Note is null ? string.Empty : $" · {Reference.Note}");
    public bool IsOk => Reference.IsOk;
    public bool IsMissing => !Reference.IsOk;
    public bool IsDerived => Reference.IsDerived;
    public string DisplayLabel => $"{Origin}  ·  {State}";

    public IImage? Preview
    {
        get => _preview;
        private set => SetProperty(ref _preview, value);
    }

    public string? PreviewError
    {
        get => _previewError;
        private set => SetProperty(ref _previewError, value);
    }

    public string Dimensions { get; private set; } = string.Empty;
    public string License { get; private set; } = string.Empty;
    public string Copyright { get; private set; } = string.Empty;

    private void LoadPreview(WorkspaceInfo workspace)
    {
        try
        {
            var rsi = RsiReader.TryLoad(workspace, Reference.RsiPath);
            if (rsi == null)
            {
                PreviewError = "RSI metadata not found.";
                return;
            }

            License = rsi.Metadata.License ?? string.Empty;
            Copyright = rsi.Metadata.Copyright ?? string.Empty;

            var state = rsi.FindState(Reference.State);
            if (state == null)
            {
                PreviewError = "State not found in meta.json.";
                return;
            }

            Dimensions = $"{state.ImageWidth?.ToString() ?? "?"}x{state.ImageHeight?.ToString() ?? "?"} sheet · {state.MetadataSizeX}x{state.MetadataSizeY} frame · {state.FrameLabel}";
            if (!File.Exists(state.PngPath))
            {
                PreviewError = "PNG not found.";
                return;
            }

            var frame = state.Frames.FirstOrDefault(candidate => candidate.Direction == 0 && candidate.Frame == 0)
                        ?? state.Frames.FirstOrDefault();
            if (frame == null)
            {
                PreviewError = "No frame layout could be computed.";
                return;
            }

            _sourceBitmap = new Bitmap(state.PngPath);
            Preview = new CroppedBitmap
            {
                Source = _sourceBitmap,
                SourceRect = new PixelRect(frame.X, frame.Y, state.MetadataSizeX, state.MetadataSizeY),
            };
        }
        catch (Exception ex)
        {
            PreviewError = "Could not load preview: " + ex.Message;
        }
    }

    public void Dispose()
    {
        if (Preview is IDisposable disposable)
            disposable.Dispose();
        _sourceBitmap?.Dispose();
        Preview = null;
        _sourceBitmap = null;
    }
}
