using Avalonia.Media;
using Avalonia.Media.Imaging;
using PrototypeStudio.App.Services;
using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.App.ViewModels;

public sealed class PixelFrameOption
{
    public PixelFrameOption(RsiFrame frame)
    {
        Frame = frame;
    }

    public RsiFrame Frame { get; }
    public string DirectionName => Frame.Direction switch
    {
        0 => "South",
        1 => "North",
        2 => "East",
        3 => "West",
        _ => $"Direction {Frame.Direction}",
    };

    public string Display => $"{DirectionName} · frame {Frame.Frame}";
    public override string ToString() => Display;
}

public sealed class MarkingPixelEditorViewModel : ObservableObject, IDisposable
{
    private readonly WorkspaceInfo _workspace;
    private readonly MarkingRecord _marking;
    private readonly MarkingSpriteRecord _sprite;
    private readonly string? _backupDirectory;
    private readonly Stack<byte[]> _undo = new();
    private RsiAsset? _rsi;
    private RsiStateAsset? _state;
    private PixelImage? _sheet;
    private PixelFrameOption? _selectedFrame;
    private byte[] _framePixels = Array.Empty<byte>();
    private Bitmap? _bitmap;
    private IImage? _preview;
    private string _selectedColor = "#FF5C8A";
    private string _status = string.Empty;
    private bool _erase;
    private bool _dirty;

    public MarkingPixelEditorViewModel(
        WorkspaceInfo workspace,
        MarkingRecord marking,
        MarkingSpriteRecord sprite,
        string? backupDirectory = null)
    {
        _workspace = workspace;
        _marking = marking;
        _sprite = sprite;
        _backupDirectory = backupDirectory;
        Frames = Array.Empty<PixelFrameOption>();
        UndoCommand = new RelayCommand(Undo, () => _undo.Count > 0);
        SaveCommand = new RelayCommand(Save, () => _dirty);
        ReloadCommand = new RelayCommand(Reload);
        Load();
    }

    public IReadOnlyList<PixelFrameOption> Frames { get; private set; }
    public RelayCommand UndoCommand { get; }
    public RelayCommand SaveCommand { get; }
    public RelayCommand ReloadCommand { get; }

    public string Title => $"{_marking.Id} · {_sprite.State}";
    public string RsiPath => _sprite.RsiPath;
    public string PngPath => _state?.PngPath ?? string.Empty;
    public int PixelWidth => _state?.MetadataSizeX ?? 32;
    public int PixelHeight => _state?.MetadataSizeY ?? 32;
    public int CanvasScale => 12;

    public PixelFrameOption? SelectedFrame
    {
        get => _selectedFrame;
        set
        {
            if (!SetProperty(ref _selectedFrame, value))
                return;

            LoadFrame();
        }
    }

    public IImage? Preview
    {
        get => _preview;
        private set => SetProperty(ref _preview, value);
    }

    public string SelectedColor
    {
        get => _selectedColor;
        set => SetProperty(ref _selectedColor, value);
    }

    public bool Erase
    {
        get => _erase;
        set => SetProperty(ref _erase, value);
    }

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public bool IsDirty
    {
        get => _dirty;
        private set
        {
            if (SetProperty(ref _dirty, value))
            {
                SaveCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public void Paint(int x, int y, bool erase)
    {
        if (_state == null || _framePixels.Length == 0)
            return;

        if (x < 0 || y < 0 || x >= PixelWidth || y >= PixelHeight)
            return;

        _undo.Push((byte[])_framePixels.Clone());

        var color = erase
            ? RgbaColor.Transparent
            : RgbaColor.Parse(SelectedColor, RgbaColor.Parse("#FF5C8A", RgbaColor.White));
        var index = (y * PixelWidth + x) * 4;
        _framePixels[index] = color.B;
        _framePixels[index + 1] = color.G;
        _framePixels[index + 2] = color.R;
        _framePixels[index + 3] = erase ? (byte)0 : color.A;

        RefreshBitmap();
        IsDirty = true;
        UndoCommand.RaiseCanExecuteChanged();
        Status = $"{x},{y} · {color.ToHex(includeAlpha: true)}";
    }

    public void Undo()
    {
        if (_undo.Count == 0)
            return;

        _framePixels = _undo.Pop();
        RefreshBitmap();
        IsDirty = true;
        UndoCommand.RaiseCanExecuteChanged();
        Status = "Undo";
    }

    public void Save()
    {
        if (_state == null || _sheet == null)
            return;

        var frame = SelectedFrame?.Frame;
        if (frame == null)
            return;

        for (var y = 0; y < PixelHeight; y++)
        {
            for (var x = 0; x < PixelWidth; x++)
            {
                var source = (y * PixelWidth + x) * 4;
                var destinationX = frame.X + x;
                var destinationY = frame.Y + y;
                if (destinationX >= _sheet.Width || destinationY >= _sheet.Height)
                    continue;

                var destination = (destinationY * _sheet.Width + destinationX) * 4;
                _sheet.Pixels[destination] = _framePixels[source];
                _sheet.Pixels[destination + 1] = _framePixels[source + 1];
                _sheet.Pixels[destination + 2] = _framePixels[source + 2];
                _sheet.Pixels[destination + 3] = _framePixels[source + 3];
            }
        }

        if (!string.IsNullOrWhiteSpace(_backupDirectory) && File.Exists(_state.PngPath))
        {
            try
            {
                new PrototypeStudio.Core.IO.BackupService(_backupDirectory).Backup(_workspace, _state.PngPath);
            }
            catch
            {
                // A failed backup should not block the explicit save; report it in the status below.
            }
        }

        if (!BitmapPixelIO.Save(_state.PngPath, _sheet))
        {
            Status = "Could not save PNG.";
            return;
        }

        IsDirty = false;
        Status = "Saved PNG.";
    }

    public void Reload()
    {
        Load();
    }

    private void Load()
    {
        _rsi = RsiReader.TryLoad(_workspace, _sprite.RsiPath);
        _state = _rsi?.FindState(_sprite.State);
        if (_state == null)
        {
            Status = "RSI state not found.";
            Frames = Array.Empty<PixelFrameOption>();
            OnPropertyChanged(nameof(Frames));
            return;
        }

        _sheet = BitmapPixelIO.Load(_state.PngPath);
        if (_sheet == null)
        {
            Status = "Could not read PNG.";
            Frames = Array.Empty<PixelFrameOption>();
            OnPropertyChanged(nameof(Frames));
            return;
        }

        Frames = _state.Frames.Select(frame => new PixelFrameOption(frame)).ToList();
        OnPropertyChanged(nameof(Frames));
        _selectedFrame = Frames.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedFrame));
        LoadFrame();
        Status = $"{_state.DimensionsLabel} · {_state.FrameLabel}";
    }

    private void LoadFrame()
    {
        if (_state == null || _sheet == null || SelectedFrame == null)
            return;

        var frame = SelectedFrame.Frame;
        _framePixels = new byte[PixelWidth * PixelHeight * 4];
        for (var y = 0; y < PixelHeight; y++)
        {
            for (var x = 0; x < PixelWidth; x++)
            {
                var sourceX = frame.X + x;
                var sourceY = frame.Y + y;
                if (sourceX >= _sheet.Width || sourceY >= _sheet.Height)
                    continue;

                var source = (sourceY * _sheet.Width + sourceX) * 4;
                var destination = (y * PixelWidth + x) * 4;
                _framePixels[destination] = _sheet.Pixels[source];
                _framePixels[destination + 1] = _sheet.Pixels[source + 1];
                _framePixels[destination + 2] = _sheet.Pixels[source + 2];
                _framePixels[destination + 3] = _sheet.Pixels[source + 3];
            }
        }

        _undo.Clear();
        UndoCommand.RaiseCanExecuteChanged();
        IsDirty = false;
        RefreshBitmap();
    }

    private void RefreshBitmap()
    {
        _bitmap?.Dispose();
        _bitmap = BitmapPixelIO.CreateBitmap(new PixelImage(PixelWidth, PixelHeight, _framePixels));
        Preview = _bitmap;
    }

    public void Dispose()
    {
        _bitmap?.Dispose();
    }
}
