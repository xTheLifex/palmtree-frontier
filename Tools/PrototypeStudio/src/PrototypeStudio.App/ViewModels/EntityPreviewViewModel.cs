using Avalonia.Media;
using Avalonia.Media.Imaging;
using PrototypeStudio.App.Services;
using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.App.ViewModels;

public sealed class EntityPreviewViewModel : ObservableObject, IDisposable
{
    private readonly PrototypeScanResult _scan;
    private readonly MarkingPreviewBuilder _builder = new();
    private readonly MarkingPreviewRenderer _renderer;
    private PrototypeRecord? _entity;
    private SpeciesRecord? _selectedSpecies;
    private PreviewDirection? _selectedDirection;
    private IImage? _preview;
    private Bitmap? _previewBitmap;
    private string _skinColor = "#DE9696";
    private string _previewStatus = "Select a prototype to preview.";
    private bool _showInhand = true;

    public EntityPreviewViewModel(WorkspaceInfo workspace, PrototypeScanResult scan)
    {
        _scan = scan;
        _renderer = new MarkingPreviewRenderer(workspace);
        SpeciesOptions = scan.Species
            .OrderBy(species => species.Id == "Human" ? 0 : 1)
            .ThenBy(species => species.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
        Directions = new[]
        {
            new PreviewDirection("South", "S", 0),
            new PreviewDirection("North", "N", 1),
            new PreviewDirection("East", "E", 2),
            new PreviewDirection("West", "W", 3),
        };
        _selectedSpecies = SpeciesOptions.FirstOrDefault();
        _selectedDirection = Directions[0];
        _skinColor = GetSpeciesSkinColor(_selectedSpecies);
    }

    public IReadOnlyList<SpeciesRecord> SpeciesOptions { get; }
    public IReadOnlyList<PreviewDirection> Directions { get; }

    public SpeciesRecord? SelectedSpecies
    {
        get => _selectedSpecies;
        set
        {
            if (!SetProperty(ref _selectedSpecies, value))
                return;

            SkinColor = GetSpeciesSkinColor(value);
            Render();
        }
    }

    public PreviewDirection? SelectedDirection
    {
        get => _selectedDirection;
        set
        {
            if (SetProperty(ref _selectedDirection, value))
                Render();
        }
    }

    public string SkinColor
    {
        get => _skinColor;
        set
        {
            if (SetProperty(ref _skinColor, value))
                Render();
        }
    }

    public bool ShowInhand
    {
        get => _showInhand;
        set
        {
            if (SetProperty(ref _showInhand, value))
                Render();
        }
    }

    public IImage? Preview
    {
        get => _preview;
        private set => SetProperty(ref _preview, value);
    }

    public string PreviewStatus
    {
        get => _previewStatus;
        private set => SetProperty(ref _previewStatus, value);
    }

    public void SetEntity(PrototypeRecord? entity)
    {
        _entity = entity;
        _showInhand = entity?.Category != PrototypeCategory.Clothing;
        OnPropertyChanged(nameof(ShowInhand));
        Render();
    }

    private void Render()
    {
        if (SelectedSpecies == null)
        {
            PreviewStatus = "Choose a species to preview.";
            return;
        }

        var skin = RgbaColor.Parse(SkinColor, RgbaColor.Parse("#DE9696", RgbaColor.White));
        var plan = _builder.Build(
            _scan,
            SelectedSpecies,
            null,
            Array.Empty<MarkingSelection>(),
            skin,
            RgbaColor.White,
            _entity,
            ShowInhand);

        _previewBitmap?.Dispose();
        _previewBitmap = _renderer.Render(plan, SelectedDirection?.Index ?? 0);
        Preview = _previewBitmap;

        var equipment = _entity == null ? "no equipment" : _entity.Id;
        PreviewStatus = $"{equipment} · {SelectedDirection?.Name ?? "South"}" +
                        (plan.Warnings.Count > 0 ? $" · {plan.Warnings.Count} warning(s)" : string.Empty);
    }

    private static string GetSpeciesSkinColor(SpeciesRecord? species)
    {
        if (species?.DefaultSkinTone is { Length: > 0 } tone)
            return tone;

        return "#DE9696";
    }

    public void Dispose()
    {
        _previewBitmap?.Dispose();
        _renderer.Dispose();
    }
}
