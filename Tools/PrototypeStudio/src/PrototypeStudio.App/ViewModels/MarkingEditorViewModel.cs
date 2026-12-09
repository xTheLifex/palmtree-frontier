using Avalonia.Media.Imaging;
using Avalonia.Media;
using PrototypeStudio.App.Services;
using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.App.ViewModels;

public sealed class MarkingCategoryFilter : ObservableObject
{
    private int _count;

    public MarkingCategoryFilter(string name, string? category)
    {
        Name = name;
        Category = category;
    }

    public string Name { get; }
    public string? Category { get; }
    public int Count
    {
        get => _count;
        set
        {
            if (SetProperty(ref _count, value))
                OnPropertyChanged(nameof(CountDisplay));
        }
    }

    public string CountDisplay => _count.ToString("N0");
    public override string ToString() => Name;
}

public sealed class PreviewDirection
{
    public PreviewDirection(string name, string shortLabel, int index)
    {
        Name = name;
        ShortLabel = shortLabel;
        Index = index;
    }

    public string Name { get; }
    public string ShortLabel { get; }
    public int Index { get; }
    public override string ToString() => Name;
}

public sealed class MarkingSpriteViewModel
{
    public MarkingSpriteViewModel(WorkspaceInfo workspace, MarkingRecord marking, MarkingSpriteRecord sprite)
    {
        Record = sprite;
        State = sprite.State;
        RsiPath = SpritePath.NormalizeRsiPath(sprite.RsiPath) ?? sprite.RsiPath;
        Layer = marking.Layering.TryGetValue(sprite.State, out var layer) ? layer : marking.BodyPart;

        var rsi = RsiReader.TryLoad(workspace, RsiPath);
        var state = rsi?.FindState(sprite.State);
        PngPath = state?.PngPath;
        IsOk = state != null && state.PngExists && state.HasValidDimensions;
        Status = rsi == null
            ? "RSI missing"
            : state == null
                ? "State missing"
                : state.PngExists
                    ? $"{state.DimensionsLabel} · {state.FrameLabel}"
                    : "PNG missing";
    }

    public MarkingSpriteRecord Record { get; }
    public string State { get; }
    public string RsiPath { get; }
    public string Layer { get; }
    public string? PngPath { get; }
    public bool IsOk { get; }
    public string Status { get; }
    public string DisplayLabel => $"{State} · {Layer}";
}

public sealed class MarkingEditorViewModel : ObservableObject, IDisposable
{
    private readonly WorkspaceInfo _workspace;
    private PrototypeScanResult _scan;
    private readonly MarkingPreviewBuilder _builder = new();
    private readonly MarkingPreviewRenderer _renderer;
    private readonly ExternalEditorLauncher _editorLauncher;
    private readonly string? _backupDirectory;
    private readonly bool _advancedUserMode;
    private IReadOnlyList<MarkingRecord> _allMarkings;
    private IReadOnlyList<MarkingRecord> _filteredMarkings = Array.Empty<MarkingRecord>();
    private IReadOnlyList<MarkingSpriteViewModel> _selectedSprites = Array.Empty<MarkingSpriteViewModel>();
    private IReadOnlyList<MarkingCategoryFilter> _categories = Array.Empty<MarkingCategoryFilter>();
    private MarkingRecord? _selectedMarking;
    private SpeciesRecord? _selectedSpecies;
    private MarkingCategoryFilter? _selectedCategory;
    private PreviewDirection? _selectedDirection;
    private MarkingSpriteViewModel? _selectedSprite;
    private CharacterReference? _reference;
    private IImage? _preview;
    private Bitmap? _previewBitmap;
    private string _searchText = string.Empty;
    private string _skinColor = "#DE9696";
    private string _markingColor = "#FF5C8A";
    private string _previewStatus = string.Empty;
    private string _referenceSummary = string.Empty;
    private string _markingYamlText = string.Empty;
    private string _markingYamlStatus = string.Empty;
    private string _newMarkingId = "PSMarkingNew";
    private string _newMarkingCategory = "Chest";
    private string _newMarkingBodyPart = "Chest";
    private string _newMarkingRsiPath = "_PS/Mobs/Customization/Markings/New.rsi";
    private string _newMarkingState = "icon";
    private string _newMarkingSpeciesRestrictions = string.Empty;
    private string _newMarkingKindAllowance = string.Empty;
    private string _newMarkingDestination = "Resources/Prototypes/_PS/Markings/Generated/PSMarkingNew.yml";
    private string _newMarkingStatus = string.Empty;
    private string _deleteStatus = string.Empty;
    private bool _newMarkingHidden;
    private bool _showHidden;
    private bool _onlyCompatible;

    public MarkingEditorViewModel(
        WorkspaceInfo workspace,
        PrototypeScanResult scan,
        ExternalEditorLauncher? editorLauncher = null,
        string? backupDirectory = null,
        bool advancedUserMode = false)
    {
        _workspace = workspace;
        _scan = scan;
        _renderer = new MarkingPreviewRenderer(workspace);
        _editorLauncher = editorLauncher ?? new ExternalEditorLauncher();
        _backupDirectory = backupDirectory;
        _advancedUserMode = advancedUserMode;
        _allMarkings = scan.Markings.OrderBy(marking => marking.Id, StringComparer.OrdinalIgnoreCase).ToList();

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

        _categories = BuildCategories();
        _selectedSpecies = SpeciesOptions.FirstOrDefault();
        _selectedCategory = _categories.FirstOrDefault();
        _selectedDirection = Directions[0];
        _skinColor = GetSpeciesSkinColor(_selectedSpecies);

        SetDirectionCommand = new RelayCommand(NextDirection);
        OpenSelectedSpriteCommand = new RelayCommand(OpenSelectedSprite);
        OpenRsiFolderCommand = new RelayCommand(OpenRsiFolder);
        ClearReferenceCommand = new RelayCommand(ClearReference);
        SaveMarkingYamlCommand = new AsyncRelayCommand(SaveMarkingYamlAsync, () => CanEditSelected);
        ReloadMarkingYamlCommand = new RelayCommand(ReloadMarkingYaml);
        CreateMarkingCommand = new AsyncRelayCommand(CreateMarkingAsync);
        DuplicateSelectedCommand = new RelayCommand(DuplicateSelected);
        CloneSelectedCommand = new AsyncRelayCommand(CloneSelectedAsync, () => SelectedMarking != null);
        MarkingBodyParts = new[]
        {
            "Head", "HeadTop", "HeadSide", "Snout", "SnoutCover", "Eyes", "Ears",
            "NeckFluff", "Chest", "Hair", "FacialHair", "Arms", "Legs", "Tail",
            "TailBehind", "TailOversuit", "TailExtras", "Overlay", "UndergarmentTop",
            "UndergarmentBottom", "Genital", "GenitalUnder", "GenitalLow", "Special",
            "UndershirtUnderclothes", "UndershirtOverclothes", "LArm", "RArm", "LHand",
            "RHand", "LLeg", "RLeg", "LLegBehind", "RLegBehind", "LFoot", "RFoot",
            "LFootBehind", "RFootBehind",
        };
        MarkingCategories = _categories
            .Where(category => category.Category != null)
            .Select(category => category.Category!)
            .ToList();
        ApplyFilter();
        SelectedMarking = FilteredMarkings.FirstOrDefault(marking => marking.Id == "VulpEar")
                          ?? FilteredMarkings.FirstOrDefault();
    }

    public IReadOnlyList<SpeciesRecord> SpeciesOptions { get; }
    public IReadOnlyList<PreviewDirection> Directions { get; }
    public RelayCommand SetDirectionCommand { get; }
    public RelayCommand OpenSelectedSpriteCommand { get; }
    public RelayCommand OpenRsiFolderCommand { get; }
    public RelayCommand ClearReferenceCommand { get; }
    public AsyncRelayCommand SaveMarkingYamlCommand { get; }
    public RelayCommand ReloadMarkingYamlCommand { get; }
    public AsyncRelayCommand CreateMarkingCommand { get; }
    public RelayCommand DuplicateSelectedCommand { get; }
    public AsyncRelayCommand CloneSelectedCommand { get; }
    public IReadOnlyList<string> MarkingBodyParts { get; }
    public IReadOnlyList<string> MarkingCategories { get; private set; }

    public IReadOnlyList<MarkingCategoryFilter> Categories
    {
        get => _categories;
        private set => SetProperty(ref _categories, value);
    }

    public IReadOnlyList<MarkingRecord> FilteredMarkings
    {
        get => _filteredMarkings;
        private set => SetProperty(ref _filteredMarkings, value);
    }

    public IReadOnlyList<MarkingSpriteViewModel> SelectedSprites
    {
        get => _selectedSprites;
        private set => SetProperty(ref _selectedSprites, value);
    }

    public MarkingRecord? SelectedMarking
    {
        get => _selectedMarking;
        set
        {
            if (!SetProperty(ref _selectedMarking, value))
                return;

            LoadSelectedMarking();
        }
    }

    public SpeciesRecord? SelectedSpecies
    {
        get => _selectedSpecies;
        set
        {
            if (!SetProperty(ref _selectedSpecies, value))
                return;

            if (!string.IsNullOrWhiteSpace(SkinColor))
                SkinColor = GetSpeciesSkinColor(value);

            ApplyFilter();
            RenderPreview();
        }
    }

    public MarkingCategoryFilter? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
                ApplyFilter();
        }
    }

    public PreviewDirection? SelectedDirection
    {
        get => _selectedDirection;
        set
        {
            if (SetProperty(ref _selectedDirection, value))
                RenderPreview();
        }
    }

    public MarkingSpriteViewModel? SelectedSprite
    {
        get => _selectedSprite;
        set => SetProperty(ref _selectedSprite, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
                ApplyFilter();
        }
    }

    public bool ShowHidden
    {
        get => _showHidden;
        set
        {
            if (SetProperty(ref _showHidden, value))
                ApplyFilter();
        }
    }

    public bool OnlyCompatible
    {
        get => _onlyCompatible;
        set
        {
            if (SetProperty(ref _onlyCompatible, value))
                ApplyFilter();
        }
    }

    public string SkinColor
    {
        get => _skinColor;
        set
        {
            if (SetProperty(ref _skinColor, value))
                RenderPreview();
        }
    }

    public string MarkingColor
    {
        get => _markingColor;
        set
        {
            if (SetProperty(ref _markingColor, value))
                RenderPreview();
        }
    }

    public string PreviewStatus
    {
        get => _previewStatus;
        private set => SetProperty(ref _previewStatus, value);
    }

    public string ReferenceSummary
    {
        get => _referenceSummary;
        private set => SetProperty(ref _referenceSummary, value);
    }

    public string MarkingYamlText
    {
        get => _markingYamlText;
        set => SetProperty(ref _markingYamlText, value);
    }

    public string MarkingYamlStatus
    {
        get => _markingYamlStatus;
        private set => SetProperty(ref _markingYamlStatus, value);
    }

    public string NewMarkingId { get => _newMarkingId; set => SetProperty(ref _newMarkingId, value); }
    public string NewMarkingCategory { get => _newMarkingCategory; set => SetProperty(ref _newMarkingCategory, value); }
    public string NewMarkingBodyPart { get => _newMarkingBodyPart; set => SetProperty(ref _newMarkingBodyPart, value); }
    public string NewMarkingRsiPath { get => _newMarkingRsiPath; set => SetProperty(ref _newMarkingRsiPath, value); }
    public string NewMarkingState { get => _newMarkingState; set => SetProperty(ref _newMarkingState, value); }
    public string NewMarkingSpeciesRestrictions { get => _newMarkingSpeciesRestrictions; set => SetProperty(ref _newMarkingSpeciesRestrictions, value); }
    public string NewMarkingKindAllowance { get => _newMarkingKindAllowance; set => SetProperty(ref _newMarkingKindAllowance, value); }
    public string NewMarkingDestination { get => _newMarkingDestination; set => SetProperty(ref _newMarkingDestination, value); }
    public string NewMarkingStatus { get => _newMarkingStatus; private set => SetProperty(ref _newMarkingStatus, value); }
    public bool NewMarkingHidden { get => _newMarkingHidden; set => SetProperty(ref _newMarkingHidden, value); }
    public string DeleteStatus { get => _deleteStatus; private set => SetProperty(ref _deleteStatus, value); }

    public bool HasReference => _reference != null;

    public IImage? Preview
    {
        get => _preview;
        private set => SetProperty(ref _preview, value);
    }

    public string SpeciesLabel => SelectedSpecies?.Id ?? "No species";
    public string MarkingId => SelectedMarking?.Id ?? string.Empty;
    public string MarkingCategory => SelectedMarking?.Category ?? string.Empty;
    public string MarkingBodyPart => SelectedMarking?.BodyPart ?? string.Empty;
    public string MarkingRestrictions => SelectedMarking?.RestrictionsLabel ?? string.Empty;
    public bool MarkingIsHidden => SelectedMarking?.Hidden == true;
    public string MarkingDetails => SelectedMarking == null
        ? string.Empty
        : $"{SelectedMarking.Sprites.Count} sprite(s) · {SelectedMarking.Category} · body part {SelectedMarking.BodyPart}";

    public bool CanEditSelected => SelectedMarking != null &&
                                   (_advancedUserMode || SelectedMarking.IsManaged);
    public bool CanDeleteSelected => SelectedMarking?.IsManaged == true;
    public bool IsSelectedReadOnly => !CanEditSelected;
    public bool ShowEditLock => SelectedMarking != null && !CanEditSelected;
    public string EditLockMessage => ShowEditLock
        ? "This marking is manually maintained and does not carry the Prototype Studio managed marker. Enable Advanced user mode in Settings and reopen the Marking Editor to edit it, or clone it into a managed _PS marking."
        : string.Empty;
    public bool MarkingIsManaged => SelectedMarking?.IsManaged == true;
    public string MarkingManagedLabel => SelectedMarking?.ManagedLabel ?? string.Empty;

    public void LoadReference(string path)
    {
        try
        {
            var text = File.ReadAllText(path);
            var reference = CharacterProfileImporter.Import(text, _scan);
            _reference = reference;
            ReferenceSummary = reference.Summary +
                               (reference.Warnings.Count > 0 ? $" · {reference.Warnings.Count} warning(s)" : string.Empty);

            if (!string.IsNullOrWhiteSpace(reference.SpeciesId) &&
                _scan.SpeciesById.TryGetValue(reference.SpeciesId, out var species))
            {
                _selectedSpecies = species;
                OnPropertyChanged(nameof(SelectedSpecies));
            }

            if (reference.SkinColor is { } skin)
                SkinColor = skin.ToHex();

            ApplyFilter();
            OnPropertyChanged(nameof(HasReference));
            OnPropertyChanged(nameof(ReferenceSummary));
            RenderPreview();
        }
        catch (Exception ex)
        {
            ReferenceSummary = "Could not import character: " + ex.Message;
            OnPropertyChanged(nameof(ReferenceSummary));
        }
    }

    public void ClearReference()
    {
        _reference = null;
        ReferenceSummary = string.Empty;
        OnPropertyChanged(nameof(HasReference));
        OnPropertyChanged(nameof(ReferenceSummary));
        RenderPreview();
    }

    public MarkingPixelEditorViewModel? CreatePixelEditor()
    {
        if (SelectedMarking == null || SelectedSprite == null)
            return null;

        return new MarkingPixelEditorViewModel(_workspace, SelectedMarking, SelectedSprite.Record, _backupDirectory);
    }

    public void RefreshPreview()
    {
        _renderer.ClearCache();
        RenderPreview();
    }

    public void OpenSelectedSprite()
    {
        var sprite = SelectedSprite;
        if (sprite?.PngPath == null || !File.Exists(sprite.PngPath))
            return;

        _editorLauncher.OpenFile(sprite.PngPath);
    }

    public void OpenRsiFolder()
    {
        var sprite = SelectedSprite;
        if (sprite == null)
            return;

        var directory = SpritePath.ResolveRsiDirectory(_workspace, sprite.RsiPath);
        if (directory != null)
            _editorLauncher.Reveal(directory);
    }

    public void NextDirection()
    {
        if (Directions.Count == 0)
            return;

        var index = SelectedDirection == null ? 0 : Directions.ToList().IndexOf(SelectedDirection);
        SelectedDirection = Directions[(index + 1) % Directions.Count];
    }

    private void LoadSelectedMarking()
    {
        if (SelectedMarking == null)
        {
            SelectedSprites = Array.Empty<MarkingSpriteViewModel>();
            SelectedSprite = null;
            MarkingYamlText = string.Empty;
            MarkingYamlStatus = string.Empty;
            OnPropertyChanged(nameof(MarkingId));
            OnPropertyChanged(nameof(MarkingCategory));
            OnPropertyChanged(nameof(MarkingBodyPart));
            OnPropertyChanged(nameof(MarkingRestrictions));
            OnPropertyChanged(nameof(MarkingIsHidden));
            OnPropertyChanged(nameof(MarkingDetails));
            OnPropertyChanged(nameof(MarkingIsManaged));
            OnPropertyChanged(nameof(MarkingManagedLabel));
            NotifyEditPermissions();
            RenderPreview();
            return;
        }

        SelectedSprites = SelectedMarking.Sprites
            .Select(sprite => new MarkingSpriteViewModel(_workspace, SelectedMarking, sprite))
            .ToList();
        SelectedSprite = SelectedSprites.FirstOrDefault();
        ReloadMarkingYaml();
        OnPropertyChanged(nameof(MarkingId));
        OnPropertyChanged(nameof(MarkingCategory));
        OnPropertyChanged(nameof(MarkingBodyPart));
        OnPropertyChanged(nameof(MarkingRestrictions));
        OnPropertyChanged(nameof(MarkingIsHidden));
        OnPropertyChanged(nameof(MarkingDetails));
        OnPropertyChanged(nameof(MarkingIsManaged));
        OnPropertyChanged(nameof(MarkingManagedLabel));
        NotifyEditPermissions();
        RenderPreview();
    }

    private void ReloadMarkingYaml()
    {
        if (SelectedMarking == null || !File.Exists(SelectedMarking.FilePath))
        {
            MarkingYamlText = string.Empty;
            MarkingYamlStatus = string.Empty;
            return;
        }

        MarkingYamlText = File.ReadAllText(SelectedMarking.FilePath);
        MarkingYamlStatus = $"{SelectedMarking.RelativePath}:{SelectedMarking.Line}";
    }

    private async Task SaveMarkingYamlAsync()
    {
        if (!CanEditSelected)
        {
            MarkingYamlStatus = EditLockMessage;
            return;
        }

        if (SelectedMarking == null)
            return;

        var service = new MarkingEditService(_workspace, _scan);
        var result = await Task.Run(() => service.SaveYaml(SelectedMarking, MarkingYamlText, _backupDirectory));
        if (!result.Ok)
        {
            MarkingYamlStatus = result.Error ?? "Could not save marking YAML.";
            return;
        }

        var id = SelectedMarking.Id;
        await ReloadScanAsync(id);
        MarkingYamlStatus = "Saved.";
    }

    public async Task CloneSelectedAsync()
    {
        if (SelectedMarking == null)
            return;

        var baseId = SelectedMarking.Id + "Variant";
        var id = baseId;
        var suffix = 2;
        while (_scan.MarkingsById.ContainsKey(id))
            id = baseId + suffix++;

        var destination = $"Resources/Prototypes/_PS/Markings/Generated/{id}.yml";
        var service = new MarkingEditService(_workspace, _scan);
        var result = await Task.Run(() => service.Clone(SelectedMarking, id, destination, _backupDirectory));
        if (!result.Ok)
        {
            NewMarkingStatus = result.Error ?? "Could not clone marking.";
            return;
        }

        NewMarkingStatus = $"Cloned {SelectedMarking.Id} as {id}.";
        await ReloadScanAsync(id);
    }

    private void NotifyEditPermissions()
    {
        OnPropertyChanged(nameof(CanEditSelected));
        OnPropertyChanged(nameof(IsSelectedReadOnly));
        OnPropertyChanged(nameof(ShowEditLock));
        OnPropertyChanged(nameof(EditLockMessage));
        OnPropertyChanged(nameof(CanDeleteSelected));
        SaveMarkingYamlCommand.RaiseCanExecuteChanged();
        CloneSelectedCommand.RaiseCanExecuteChanged();
    }

    private void DuplicateSelected()
    {
        if (SelectedMarking == null)
            return;

        NewMarkingId = SelectedMarking.Id + "Variant";
        NewMarkingCategory = SelectedMarking.Category;
        NewMarkingBodyPart = SelectedMarking.BodyPart;
        var sprite = SelectedMarking.Sprites.FirstOrDefault();
        if (sprite != null)
        {
            NewMarkingRsiPath = sprite.RsiPath;
            NewMarkingState = sprite.State;
        }

        NewMarkingSpeciesRestrictions = string.Join(", ", SelectedMarking.SpeciesRestrictions);
        NewMarkingKindAllowance = string.Join(", ", SelectedMarking.KindAllowance);
        NewMarkingHidden = SelectedMarking.Hidden;
        NewMarkingDestination = $"Resources/Prototypes/_PS/Markings/Generated/{NewMarkingId}.yml";
        NewMarkingStatus = "Loaded selected marking into the form.";
    }

    public async Task DeleteSelectedAsync()
    {
        if (!CanDeleteSelected || SelectedMarking == null)
            return;

        var source = SelectedMarking;
        var service = new MarkingEditService(_workspace, _scan);
        var result = await Task.Run(() => service.Delete(source, _backupDirectory));
        if (!result.Ok)
        {
            DeleteStatus = result.Error ?? "Could not delete marking.";
            return;
        }

        DeleteStatus = $"Deleted {source.Id}.";
        await ReloadScanAsync(null);
    }

    public async Task CreateMarkingAsync()
    {
        var request = new MarkingCreateRequest
        {
            Id = NewMarkingId,
            Category = NewMarkingCategory,
            BodyPart = NewMarkingBodyPart,
            RsiPath = NewMarkingRsiPath,
            State = NewMarkingState,
            SpeciesRestrictions = SplitList(NewMarkingSpeciesRestrictions),
            KindAllowance = SplitList(NewMarkingKindAllowance),
            Hidden = NewMarkingHidden,
            DestinationFile = NewMarkingDestination,
        };

        var service = new MarkingEditService(_workspace, _scan);
        var result = await Task.Run(() => service.Create(request, _backupDirectory));
        if (!result.Ok)
        {
            NewMarkingStatus = result.Error ?? "Could not create marking.";
            return;
        }

        NewMarkingStatus = $"Created {NewMarkingId}.";
        await ReloadScanAsync(NewMarkingId);
    }

    private async Task ReloadScanAsync(string? preserveId)
    {
        var scan = await Task.Run(() => PrototypeScanner.Scan(_workspace));
        _scan = scan;
        _allMarkings = scan.Markings.OrderBy(marking => marking.Id, StringComparer.OrdinalIgnoreCase).ToList();
        var previousCategory = SelectedCategory?.Category;
        Categories = BuildCategories();
        SelectedCategory = Categories.FirstOrDefault(category => category.Category == previousCategory)
                           ?? Categories.FirstOrDefault();
        MarkingCategories = Categories.Where(category => category.Category != null)
            .Select(category => category.Category!)
            .ToList();
        OnPropertyChanged(nameof(MarkingCategories));
        _renderer.ClearCache();
        ApplyFilter();

        if (!string.IsNullOrWhiteSpace(preserveId) && scan.MarkingsById.TryGetValue(preserveId, out var preserved))
            SelectedMarking = FilteredMarkings.FirstOrDefault(marking => marking.Id == preserveId) ?? preserved;
    }

    private static List<string> SplitList(string text)
    {
        return text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }

    private void ApplyFilter()
    {
        var query = _allMarkings.AsEnumerable();

        if (SelectedCategory?.Category is { } category)
            query = query.Where(marking => string.Equals(marking.Category, category, StringComparison.OrdinalIgnoreCase));

        if (!ShowHidden)
            query = query.Where(marking => !marking.Hidden);

        if (OnlyCompatible && SelectedSpecies != null)
        {
            query = query.Where(marking => IsAllowedForSpecies(marking, SelectedSpecies));
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var search = SearchText.Trim();
            query = query.Where(marking =>
                marking.Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                marking.Category.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                marking.BodyPart.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        FilteredMarkings = query
            .OrderBy(marking => marking.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (SelectedMarking == null || !FilteredMarkings.Contains(SelectedMarking))
            SelectedMarking = FilteredMarkings.FirstOrDefault(marking => marking.Id == "VulpEar")
                          ?? FilteredMarkings.FirstOrDefault();
    }

    private IReadOnlyList<MarkingCategoryFilter> BuildCategories()
    {
        var categories = _allMarkings
            .Select(marking => marking.Category)
            .Where(category => !string.IsNullOrWhiteSpace(category))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(category => category, StringComparer.OrdinalIgnoreCase)
            .Select(category => new MarkingCategoryFilter(category, category))
            .ToList();

        var all = new MarkingCategoryFilter("All markings", null)
        {
            Count = _allMarkings.Count,
        };

        foreach (var category in categories)
        {
            category.Count = _allMarkings.Count(marking =>
                string.Equals(marking.Category, category.Category, StringComparison.OrdinalIgnoreCase));
        }

        return new[] { all }.Concat(categories).ToList();
    }

    private void RenderPreview()
    {
        if (SelectedSpecies == null)
        {
            PreviewStatus = "Choose a species to preview.";
            return;
        }

        var skin = RgbaColor.Parse(SkinColor, RgbaColor.Parse("#DE9696", RgbaColor.White));
        var markingColor = RgbaColor.Parse(MarkingColor, RgbaColor.Parse("#FF5C8A", RgbaColor.White));
        var plan = _builder.Build(
            _scan,
            SelectedSpecies,
            SelectedMarking,
            _reference?.Markings ?? Array.Empty<MarkingSelection>(),
            skin,
            markingColor);

        _previewBitmap?.Dispose();
        _previewBitmap = _renderer.Render(plan, SelectedDirection?.Index ?? 0);
        Preview = _previewBitmap;
        PreviewStatus = $"{plan.Layers.Count} layer(s) · {SelectedDirection?.Name ?? "South"}" +
                        (plan.Warnings.Count > 0 ? $" · {plan.Warnings.Count} warning(s)" : string.Empty);
    }

    private static bool IsAllowedForSpecies(MarkingRecord marking, SpeciesRecord species)
    {
        if (marking.SpeciesRestrictions.Count == 0)
            return true;

        if (marking.SpeciesRestrictions.Contains(species.Id, StringComparer.Ordinal))
            return true;

        return marking.KindAllowance.Any(kind =>
            species.Kind.Contains(kind, StringComparer.Ordinal));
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
