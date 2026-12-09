using System.IO;
using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.IO;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Validation;
using PrototypeStudio.Core.Workspace;
using YamlDotNet.RepresentationModel;

namespace PrototypeStudio.App.ViewModels;

public sealed class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly SettingsService _settingsService;
    private readonly PrototypeFileService _files = new();
    private readonly LinterRunner _linterRunner = new();
    private StudioSettings _settings;
    private WorkspaceInfo? _workspace;
    private PrototypeScanResult? _scan;
    private InheritanceResolver? _inheritance;
    private IReadOnlyList<PrototypeRecord> _all = Array.Empty<PrototypeRecord>();
    private IReadOnlyList<PrototypeRecord> _filteredPrototypes = Array.Empty<PrototypeRecord>();
    private IReadOnlyList<AssetReferenceViewModel> _assets = Array.Empty<AssetReferenceViewModel>();
    private IReadOnlyList<ComponentFieldViewModel> _quickFields = Array.Empty<ComponentFieldViewModel>();
    private IReadOnlyList<MarkingRecord> _filteredMarkings = Array.Empty<MarkingRecord>();
    private MarkingRecord? _selectedMarking;
    private string _markingId = string.Empty;
    private string _markingCategory = string.Empty;
    private string _markingBodyPart = string.Empty;
    private string _markingRestrictions = string.Empty;
    private string _markingManagedLabel = string.Empty;
    private string _markingSpriteSummary = string.Empty;
    private string _markingFile = string.Empty;
    private bool _markingIsManaged;
    private PrototypeRecord? _selectedPrototype;
    private CategoryFilter? _selectedCategory;
    private AssetReferenceViewModel? _selectedAsset;
    private string _workspacePath = string.Empty;
    private string _statusText = "Ready.";
    private string _searchText = string.Empty;
    private bool _isBusy;
    private string _detailName = string.Empty;
    private string _detailId = string.Empty;
    private string _detailCategory = string.Empty;
    private string _detailParents = string.Empty;
    private string _detailFile = string.Empty;
    private string _detailLine = string.Empty;
    private string _detailComponents = string.Empty;
    private string _detailWarnings = string.Empty;
    private bool _detailIsManaged;
    private string _detailManagedLabel = string.Empty;
    private string _overviewName = string.Empty;
    private string _overviewDescription = string.Empty;
    private string _overviewSuffix = string.Empty;
    private string _yamlText = string.Empty;
    private string _yamlStatus = string.Empty;
    private string _assetSummary = string.Empty;
    private string _variantId = string.Empty;
    private string _variantName = string.Empty;
    private string _variantDescription = string.Empty;
    private string _variantSuffix = string.Empty;
    private string _variantDestination = string.Empty;
    private string _variantRsiPath = string.Empty;
    private string _variantStatus = string.Empty;
    private bool _variantCopyTextures;
    private string _linterOutput = string.Empty;
    private string _resultSummary = "Load a workspace to begin.";
    private EntityPreviewViewModel? _entityPreview;
    private string _editorName = string.Empty;
    private string _editorCommand = string.Empty;
    private string _backupDirectorySetting = string.Empty;
    private bool _backupsEnabled;
    private bool _advancedUserMode;
    private bool _copyTexturesByDefault;
    private bool _managedOnly;
    private string _managedSummary = string.Empty;
    private int _selectionVersion;
    private Task _selectionTask = Task.CompletedTask;

    public MainWindowViewModel(SettingsService? settingsService = null)
    {
        _settingsService = settingsService ?? new SettingsService();
        _settings = _settingsService.Load();
        EditorLauncher = new ExternalEditorLauncher
        {
            ConfiguredCommand = _settings.ExternalEditorCommand,
        };
        _editorName = EditorLauncher.Detect().Name;
        _editorCommand = _settings.ExternalEditorCommand ?? string.Empty;
        _backupDirectorySetting = _settings.BackupDirectory ?? string.Empty;
        _backupsEnabled = _settings.BackupsEnabled;
        _advancedUserMode = _settings.AdvancedUserMode;
        _copyTexturesByDefault = _settings.CopyTexturesByDefault;

        Categories = new[]
        {
            new CategoryFilter("All entities", null),
            new CategoryFilter("Clothes", PrototypeCategory.Clothing),
            new CategoryFilter("Guns", PrototypeCategory.Gun),
            new CategoryFilter("Melee", PrototypeCategory.Melee),
            new CategoryFilter("Projectiles", PrototypeCategory.Projectile),
            new CategoryFilter("Items", PrototypeCategory.Item),
            new CategoryFilter("Other", PrototypeCategory.Other),
            new CategoryFilter("Markings", null, isMarkings: true),
        };
        SelectedCategory = Categories[1]; // clothing-first default

        LoadWorkspaceCommand = new AsyncRelayCommand(LoadWorkspaceAsync);
        RescanCommand = new AsyncRelayCommand(RescanAsync);
        SaveOverviewCommand = new AsyncRelayCommand(SaveOverviewAsync, () => CanEditSelected);
        SaveYamlCommand = new AsyncRelayCommand(SaveYamlAsync, () => CanEditSelected);
        SaveQuickFieldsCommand = new AsyncRelayCommand(SaveQuickFieldsAsync, () => CanEditSelected);
        ReloadYamlCommand = new RelayCommand(ReloadYaml);
        RefreshSelectedCommand = new AsyncRelayCommand(RefreshSelectedAsync);
        CreateVariantCommand = new AsyncRelayCommand(CreateVariantAsync);
        OpenSelectedAssetCommand = new RelayCommand(OpenSelectedAsset);
        OpenAllAssetsCommand = new RelayCommand(OpenAllAssets);
        OpenRsiFolderCommand = new RelayCommand(OpenRsiFolder);
        OpenMetaCommand = new RelayCommand(OpenMeta);
        OpenSourceFolderCommand = new RelayCommand(OpenSourceFolder);
        RunLinterCommand = new AsyncRelayCommand(RunLinterAsync);
        SaveSettingsCommand = new RelayCommand(SaveSettings);
        CloneSelectedMarkingCommand = new AsyncRelayCommand(CloneSelectedMarkingAsync);
    }

    public IReadOnlyList<CategoryFilter> Categories { get; }

    public ExternalEditorLauncher EditorLauncher { get; }

    public AsyncRelayCommand LoadWorkspaceCommand { get; }
    public AsyncRelayCommand RescanCommand { get; }
    public AsyncRelayCommand SaveOverviewCommand { get; }
    public AsyncRelayCommand SaveYamlCommand { get; }
    public AsyncRelayCommand SaveQuickFieldsCommand { get; }
    public RelayCommand ReloadYamlCommand { get; }
    public AsyncRelayCommand RefreshSelectedCommand { get; }
    public AsyncRelayCommand CreateVariantCommand { get; }
    public RelayCommand OpenSelectedAssetCommand { get; }
    public RelayCommand OpenAllAssetsCommand { get; }
    public RelayCommand OpenRsiFolderCommand { get; }
    public RelayCommand OpenMetaCommand { get; }
    public RelayCommand OpenSourceFolderCommand { get; }
    public AsyncRelayCommand RunLinterCommand { get; }
    public RelayCommand SaveSettingsCommand { get; }
    public AsyncRelayCommand CloneSelectedMarkingCommand { get; }

    public string WorkspacePath
    {
        get => _workspacePath;
        set => SetProperty(ref _workspacePath, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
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

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
                OnPropertyChanged(nameof(BusyLabel));
        }
    }

    public string BusyLabel => IsBusy ? "Working…" : "Idle";

    public CategoryFilter? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
                ApplyFilter();
        }
    }

    public IReadOnlyList<PrototypeRecord> FilteredPrototypes
    {
        get => _filteredPrototypes;
        private set => SetProperty(ref _filteredPrototypes, value);
    }

    public IReadOnlyList<MarkingRecord> FilteredMarkings
    {
        get => _filteredMarkings;
        private set => SetProperty(ref _filteredMarkings, value);
    }

    public MarkingRecord? SelectedMarking
    {
        get => _selectedMarking;
        set
        {
            if (!SetProperty(ref _selectedMarking, value))
                return;

            MarkingId = value?.Id ?? string.Empty;
            MarkingCategory = value?.Category ?? string.Empty;
            MarkingBodyPart = value?.BodyPart ?? string.Empty;
            MarkingRestrictions = value?.RestrictionsLabel ?? string.Empty;
            MarkingIsManaged = value?.IsManaged == true;
            MarkingManagedLabel = value?.ManagedLabel ?? string.Empty;
            MarkingSpriteSummary = value == null
                ? string.Empty
                : string.Join("\n", value.Sprites.Select(sprite => $"{sprite.State} · {sprite.RsiPath}"));
            MarkingFile = value?.RelativePath ?? string.Empty;
            OnPropertyChanged(nameof(CanDeleteSelectedMarking));
            if (value != null)
                StatusText = $"Selected marking {value.Id}.";
        }
    }

    public string ListTitle => IsMarkingView ? "Markings" : "Prototypes";
    public bool IsMarkingView => SelectedCategory?.IsMarkings == true;
    public bool IsEntityView => !IsMarkingView;
    public bool HasNoMarkingResults => IsMarkingView && _scan != null && FilteredMarkings.Count == 0;

    public string MarkingId { get => _markingId; private set => SetProperty(ref _markingId, value); }
    public string MarkingCategory { get => _markingCategory; private set => SetProperty(ref _markingCategory, value); }
    public string MarkingBodyPart { get => _markingBodyPart; private set => SetProperty(ref _markingBodyPart, value); }
    public string MarkingRestrictions { get => _markingRestrictions; private set => SetProperty(ref _markingRestrictions, value); }
    public bool MarkingIsManaged { get => _markingIsManaged; private set => SetProperty(ref _markingIsManaged, value); }
    public string MarkingManagedLabel { get => _markingManagedLabel; private set => SetProperty(ref _markingManagedLabel, value); }
    public string MarkingSpriteSummary { get => _markingSpriteSummary; private set => SetProperty(ref _markingSpriteSummary, value); }
    public string MarkingFile { get => _markingFile; private set => SetProperty(ref _markingFile, value); }

    public PrototypeRecord? SelectedPrototype
    {
        get => _selectedPrototype;
        set
        {
            if (SetProperty(ref _selectedPrototype, value))
            {
                OnPropertyChanged(nameof(CanDeleteSelected));
                _entityPreview?.SetEntity(value);
                NotifyEditPermissions();
                _selectionTask = LoadSelectedAsync(value);
            }
        }
    }

    public Task SelectionTask => _selectionTask;

    public IReadOnlyList<AssetReferenceViewModel> Assets
    {
        get => _assets;
        private set => SetProperty(ref _assets, value);
    }

    public IReadOnlyList<ComponentFieldViewModel> QuickFields
    {
        get => _quickFields;
        private set => SetProperty(ref _quickFields, value);
    }

    public AssetReferenceViewModel? SelectedAsset
    {
        get => _selectedAsset;
        set => SetProperty(ref _selectedAsset, value);
    }

    public string EditorName
    {
        get => _editorName;
        private set => SetProperty(ref _editorName, value);
    }

    public string EditorCommand
    {
        get => _editorCommand;
        set => SetProperty(ref _editorCommand, value);
    }

    public string BackupDirectorySetting
    {
        get => _backupDirectorySetting;
        set => SetProperty(ref _backupDirectorySetting, value);
    }

    public bool BackupsEnabled
    {
        get => _backupsEnabled;
        set => SetProperty(ref _backupsEnabled, value);
    }

    public bool AdvancedUserMode
    {
        get => _advancedUserMode;
        set
        {
            if (!SetProperty(ref _advancedUserMode, value))
                return;

            // Apply immediately; Save settings persists the choice.
            _settings.AdvancedUserMode = value;
            NotifyEditPermissions();
        }
    }

    public bool CopyTexturesByDefault
    {
        get => _copyTexturesByDefault;
        set => SetProperty(ref _copyTexturesByDefault, value);
    }

    public bool ManagedOnly
    {
        get => _managedOnly;
        set
        {
            if (!SetProperty(ref _managedOnly, value))
                return;

            RefreshCategoryCounts();
            ApplyFilter();
        }
    }

    public string ManagedSummary
    {
        get => _managedSummary;
        private set => SetProperty(ref _managedSummary, value);
    }

    public bool CanEditSelected => SelectedPrototype != null &&
                                   (_settings.AdvancedUserMode || SelectedPrototype.IsManaged);
    public bool CanDeleteSelected => SelectedPrototype?.IsManaged == true;
    public bool CanDeleteSelectedMarking => SelectedMarking?.IsManaged == true;

    public bool IsSelectedReadOnly => !CanEditSelected;

    public bool ShowEditLock => SelectedPrototype != null && !CanEditSelected;

    public string EditLockMessage => ShowEditLock
        ? "This prototype is manually maintained and does not carry the Prototype Studio managed marker. Enable Advanced user mode in Settings to edit it, or duplicate it into a managed _PS variant."
        : string.Empty;

    public string SettingsPath => _settingsService.SettingsPath;

    public WorkspaceInfo? Workspace => _workspace;
    public PrototypeScanResult? Scan => _scan;
    public bool CanOpenMarkingEditor => _workspace != null && _scan != null;
    public bool CanOpenPaperworkEditor => _workspace != null && _scan != null;
    public EntityPreviewViewModel? EntityPreview => _entityPreview;
    public string? BackupDirectoryPath => BackupDirectory;

    public string DetailName { get => _detailName; private set => SetProperty(ref _detailName, value); }
    public string DetailId { get => _detailId; private set => SetProperty(ref _detailId, value); }
    public string DetailCategory { get => _detailCategory; private set => SetProperty(ref _detailCategory, value); }
    public string DetailParents { get => _detailParents; private set => SetProperty(ref _detailParents, value); }
    public string DetailFile { get => _detailFile; private set => SetProperty(ref _detailFile, value); }
    public string DetailLine { get => _detailLine; private set => SetProperty(ref _detailLine, value); }
    public string DetailComponents { get => _detailComponents; private set => SetProperty(ref _detailComponents, value); }
    public string DetailWarnings { get => _detailWarnings; private set => SetProperty(ref _detailWarnings, value); }
    public bool DetailIsManaged { get => _detailIsManaged; private set => SetProperty(ref _detailIsManaged, value); }
    public string DetailManagedLabel { get => _detailManagedLabel; private set => SetProperty(ref _detailManagedLabel, value); }
    public string OverviewName { get => _overviewName; set => SetProperty(ref _overviewName, value); }
    public string OverviewDescription { get => _overviewDescription; set => SetProperty(ref _overviewDescription, value); }
    public string OverviewSuffix { get => _overviewSuffix; set => SetProperty(ref _overviewSuffix, value); }
    public string YamlText { get => _yamlText; set => SetProperty(ref _yamlText, value); }
    public string YamlStatus { get => _yamlStatus; private set => SetProperty(ref _yamlStatus, value); }
    public string AssetSummary { get => _assetSummary; private set => SetProperty(ref _assetSummary, value); }
    public string VariantId { get => _variantId; set => SetProperty(ref _variantId, value); }
    public string VariantName { get => _variantName; set => SetProperty(ref _variantName, value); }
    public string VariantDescription { get => _variantDescription; set => SetProperty(ref _variantDescription, value); }
    public string VariantSuffix { get => _variantSuffix; set => SetProperty(ref _variantSuffix, value); }
    public string VariantDestination { get => _variantDestination; set => SetProperty(ref _variantDestination, value); }
    public string VariantRsiPath { get => _variantRsiPath; set => SetProperty(ref _variantRsiPath, value); }
    public string VariantStatus { get => _variantStatus; private set => SetProperty(ref _variantStatus, value); }
    public bool VariantCopyTextures { get => _variantCopyTextures; set => SetProperty(ref _variantCopyTextures, value); }
    public string LinterOutput { get => _linterOutput; private set => SetProperty(ref _linterOutput, value); }
    public string ResultSummary { get => _resultSummary; private set => SetProperty(ref _resultSummary, value); }
    public bool HasNoResults => _all.Count > 0 && FilteredPrototypes.Count == 0;

    public async Task InitializeAsync()
    {
        var workspace = !string.IsNullOrWhiteSpace(_settings.LastWorkspace)
            ? WorkspaceLocator.Find(_settings.LastWorkspace)
            : null;
        workspace ??= WorkspaceLocator.Find(Directory.GetCurrentDirectory());

        if (workspace == null)
        {
            StatusText = "No SS14 checkout found. Paste the repository root above and press Load.";
            return;
        }

        WorkspacePath = workspace.RootPath;
        await LoadWorkspaceAsync();
    }

    private async Task LoadWorkspaceAsync()
    {
        var workspace = WorkspaceLocator.Find(WorkspacePath);
        if (workspace == null)
        {
            StatusText = "That path is not inside an SS14 checkout (Resources/Prototypes, Resources/Textures, Content.Shared and RobustToolbox are required).";
            return;
        }

        _workspace = workspace;
        OnPropertyChanged(nameof(Workspace));
        WorkspacePath = workspace.RootPath;
        _settings.LastWorkspace = workspace.RootPath;
        _settingsService.Save(_settings);
        EditorName = EditorLauncher.Detect().Name;
        await ScanCoreAsync(null);
    }

    private async Task RescanAsync()
    {
        if (_workspace == null)
        {
            await LoadWorkspaceAsync();
            return;
        }

        await ScanCoreAsync(SelectedPrototype?.Id);
    }

    private async Task ScanCoreAsync(string? preserveId)
    {
        if (_workspace == null)
            return;

        IsBusy = true;
        StatusText = "Scanning prototypes...";
        try
        {
            var progress = new Progress<string>(message => StatusText = message);
            var workspace = _workspace;
            var scan = await Task.Run(() => PrototypeScanner.Scan(workspace, progress));
            _scan = scan;
            OnPropertyChanged(nameof(Scan));
            OnPropertyChanged(nameof(CanOpenMarkingEditor));
            OnPropertyChanged(nameof(CanOpenPaperworkEditor));
            _entityPreview?.Dispose();
            _entityPreview = new EntityPreviewViewModel(workspace, scan);
            OnPropertyChanged(nameof(EntityPreview));
            _inheritance = new InheritanceResolver(scan);
            _all = scan.Records;
            RefreshCategoryCounts();
            ManagedSummary = $"{scan.Records.Count(record => record.IsManaged) + scan.Markings.Count(marking => marking.IsManaged):N0} managed";

            ApplyFilter();

            var message = $"Loaded {scan.Records.Count} entity prototypes from {scan.ById.Count} unique ids in {scan.Elapsed.TotalSeconds:0.0}s.";
            if (scan.Duplicates.Count > 0)
                message += $" {scan.Duplicates.Count} duplicate id(s).";
            if (scan.Warnings.Count > 0)
                message += $" {scan.Warnings.Count} parse warning(s).";
            StatusText = message;

            if (!string.IsNullOrWhiteSpace(preserveId) && scan.ById.TryGetValue(preserveId, out var preserved))
                SelectedPrototype = FilteredPrototypes.FirstOrDefault(record => record.Id == preserved.Id) ?? preserved;
            else if (SelectedPrototype == null || !FilteredPrototypes.Contains(SelectedPrototype))
            {
                SelectedPrototype = SelectedCategory?.Category == null
                    ? FilteredPrototypes.FirstOrDefault(record => record.Category == PrototypeCategory.Clothing)
                      ?? FilteredPrototypes.FirstOrDefault()
                    : FilteredPrototypes.FirstOrDefault();
            }
        }
        catch (Exception ex)
        {
            StatusText = "Scan failed: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplyFilter()
    {
        OnPropertyChanged(nameof(IsMarkingView));
        OnPropertyChanged(nameof(IsEntityView));
        OnPropertyChanged(nameof(ListTitle));

        if (IsMarkingView)
        {
            IEnumerable<MarkingRecord> markingQuery = _scan?.Markings ?? Array.Empty<MarkingRecord>();
            if (ManagedOnly)
                markingQuery = markingQuery.Where(marking => marking.IsManaged);
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var search = SearchText.Trim();
                markingQuery = markingQuery.Where(marking =>
                    marking.Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    marking.Category.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    marking.BodyPart.Contains(search, StringComparison.OrdinalIgnoreCase));
            }

            FilteredMarkings = markingQuery
                .OrderBy(marking => marking.Id, StringComparer.OrdinalIgnoreCase)
                .ToList();
            ResultSummary = _scan == null
                ? "No markings loaded."
                : $"{FilteredMarkings.Count:N0} shown · {_scan.Markings.Count:N0} markings" +
                  (ManagedOnly ? " · managed only" : string.Empty);
            OnPropertyChanged(nameof(HasNoMarkingResults));

            if (SelectedMarking == null || !FilteredMarkings.Contains(SelectedMarking))
                SelectedMarking = FilteredMarkings.FirstOrDefault();
            return;
        }

        IEnumerable<PrototypeRecord> query = _all;
        if (SelectedCategory?.Category is { } category)
            query = query.Where(record => record.Category == category);

        if (ManagedOnly)
            query = query.Where(record => record.IsManaged);

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var search = SearchText.Trim();
            query = query.Where(record =>
                record.Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (record.Name?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (record.Description?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                record.RelativePath.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                record.Parents.Any(parent => parent.Contains(search, StringComparison.OrdinalIgnoreCase)));
        }

        FilteredPrototypes = query
            .OrderBy(record => record.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(record => record.Id, StringComparer.Ordinal)
            .ToList();

        ResultSummary = _all.Count == 0
            ? "No prototypes loaded."
            : $"{FilteredPrototypes.Count:N0} shown · {_all.Count:N0} total" +
              (ManagedOnly ? " · managed only" : string.Empty);
        OnPropertyChanged(nameof(HasNoResults));
        OnPropertyChanged(nameof(HasNoMarkingResults));

        if (SelectedPrototype != null && !FilteredPrototypes.Contains(SelectedPrototype))
            SelectedPrototype = FilteredPrototypes.FirstOrDefault();
    }

    private async Task LoadSelectedAsync(PrototypeRecord? record)
    {
        var version = ++_selectionVersion;
        DisposeAssets();

        if (record == null || _workspace == null || _scan == null)
        {
            ClearDetails();
            return;
        }

        try
        {
            var workspace = _workspace;
            var scan = _scan;
            var textFile = await Task.Run(() => _files.Read(record.FilePath));
            var inheritance = new InheritanceResolver(scan);
            var components = await Task.Run(() => inheritance.ResolveComponents(record));
            var references = await Task.Run(() => new SpriteResolver(workspace, inheritance).Resolve(record));

            if (version != _selectionVersion)
                return;

            DetailName = record.DisplayName;
            DetailId = record.Id;
            DetailCategory = record.CategoryLabel + (record.Abstract ? " · abstract" : string.Empty);
            DetailParents = record.ParentsLabel;
            DetailFile = record.RelativePath;
            DetailLine = record.Line.ToString();
            DetailComponents = string.Join(", ", components.Keys.OrderBy(key => key, StringComparer.Ordinal));
            DetailIsManaged = record.IsManaged;
            DetailManagedLabel = record.ManagedLabel;
            OverviewName = record.Name ?? string.Empty;
            OverviewDescription = record.Description ?? string.Empty;
            OverviewSuffix = record.Suffix ?? string.Empty;
            YamlText = textFile.Text;
            YamlStatus = $"{record.RelativePath}:{record.Line} · {textFile.Text.Length:N0} chars";

            var warnings = new List<string>();
            var missingParents = inheritance.GetMissingParents(record);
            if (missingParents.Count > 0)
                warnings.Add("Missing parents: " + string.Join(", ", missingParents));
            if (scan.Duplicates.Any(duplicate => duplicate.Id == record.Id))
                warnings.Add("This prototype id is duplicated in the workspace.");
            if (references.Count == 0)
                warnings.Add("No sprite references resolved for this entity.");
            var missingAssets = references.Count(reference =>
                !reference.IsOk && (!reference.IsDerived || reference.ComponentType == "Clothing"));
            if (missingAssets > 0)
                warnings.Add($"{missingAssets} required sprite reference(s) are missing an RSI, state or PNG.");
            DetailWarnings = string.Join("\n", warnings);

            QuickFields = ComponentSchemaCatalog.GetFields(components)
                .Select(definition => new ComponentFieldViewModel(
                    definition,
                    GetFieldValue(components[definition.ComponentType], definition.Field)))
                .ToList();

            Assets = references
                .Select(reference => new AssetReferenceViewModel(workspace, reference))
                .ToList();
            SelectedAsset = Assets.FirstOrDefault(asset => asset.IsOk) ?? Assets.FirstOrDefault();
            AssetSummary = $"{Assets.Count} reference(s), {Assets.Count(asset => asset.IsOk)} OK, {Assets.Count(asset => !asset.IsOk)} missing.";

            SetVariantDefaults(record, references);
            StatusText = $"Selected {record.Id}.";
        }
        catch (Exception ex)
        {
            if (version == _selectionVersion)
            {
                StatusText = "Could not load the selected prototype: " + ex.Message;
                ClearDetails();
            }
        }
    }

    private void SetVariantDefaults(PrototypeRecord record, IReadOnlyList<SpriteReference> references)
    {
        var baseId = record.Id + "Variant";
        VariantId = baseId;
        VariantName = record.DisplayName + " variant";
        VariantDescription = record.Description ?? string.Empty;
        VariantSuffix = record.Suffix ?? string.Empty;
        VariantCopyTextures = CopyTexturesByDefault;
        VariantStatus = string.Empty;

        if (_workspace == null)
            return;

        var sourceDirectory = Path.GetDirectoryName(record.FilePath)!;
        var relativeDirectory = Path.GetRelativePath(_workspace.RootPath, sourceDirectory).Replace('\\', '/');
        var targetDirectory = relativeDirectory.StartsWith("Resources/Prototypes/_PS/", StringComparison.Ordinal)
            ? sourceDirectory
            : Path.Combine(_workspace.PrototypesPath, "_PS", "PrototypeStudio");

        VariantDestination = Path.GetRelativePath(
            _workspace.RootPath,
            Path.Combine(targetDirectory, baseId + ".yml")).Replace('\\', '/');

        var rsi = references.FirstOrDefault(reference => reference.RsiPath != null)?.RsiPath;
        if (rsi == null)
        {
            VariantRsiPath = string.Empty;
            return;
        }

        var rsiDirectory = Path.GetDirectoryName(rsi)?.Replace('\\', '/') ?? string.Empty;
        if (rsi.StartsWith("_PS/", StringComparison.Ordinal))
        {
            VariantRsiPath = string.IsNullOrWhiteSpace(rsiDirectory)
                ? baseId + ".rsi"
                : rsiDirectory + "/" + baseId + ".rsi";
        }
        else
        {
            var category = record.Category == PrototypeCategory.Clothing ? "Clothing" : "Objects";
            VariantRsiPath = $"_PS/{category}/Resprited/{baseId}.rsi";
        }
    }

    private async Task SaveOverviewAsync()
    {
        if (!CanEditSelected)
        {
            StatusText = EditLockMessage;
            return;
        }

        if (SelectedPrototype == null || _workspace == null)
            return;

        var record = SelectedPrototype;
        var backup = BackupDirectory;
        IsBusy = true;
        try
        {
            var service = new PrototypeEditService(_workspace);
            var result = await Task.Run(() => service.EditTopLevel(
                record,
                OverviewName,
                OverviewDescription,
                OverviewSuffix,
                backup));

            if (!result.Ok)
            {
                StatusText = result.Error ?? "Could not save the prototype.";
                return;
            }

            StatusText = result.BackupPath == null
                ? "No changes to save."
                : $"Saved {record.RelativePath} (backup: {result.BackupPath}).";
            await ScanCoreAsync(record.Id);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SaveQuickFieldsAsync()
    {
        if (!CanEditSelected)
        {
            StatusText = EditLockMessage;
            return;
        }

        if (SelectedPrototype == null || _workspace == null)
            return;

        var changed = QuickFields.Where(field => field.IsDirty).ToList();
        if (changed.Count == 0)
        {
            StatusText = "No quick fields changed.";
            return;
        }

        var record = SelectedPrototype;
        IsBusy = true;
        try
        {
            var edits = new List<ComponentScalarEdit>();
            foreach (var field in changed)
            {
                if (field.Definition.Kind == FieldEditorKind.Sequence)
                {
                    var values = field.Value
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .ToList();
                    if (values.Count == 0)
                    {
                        StatusText = $"{field.Label} cannot be empty.";
                        return;
                    }

                    edits.Add(new ComponentScalarEdit
                    {
                        ComponentType = field.ComponentType,
                        Field = field.Field,
                        Values = values,
                    });
                }
                else
                {
                    edits.Add(new ComponentScalarEdit
                    {
                        ComponentType = field.ComponentType,
                        Field = field.Field,
                        Value = field.Value,
                    });
                }
            }

            var service = new PrototypeEditService(_workspace);
            var result = await Task.Run(() => service.EditComponentFields(record, edits, BackupDirectory));
            if (!result.Ok)
            {
                StatusText = "Quick fields not saved: " + (result.Error ?? "unknown error");
                return;
            }

            StatusText = $"Saved {changed.Count} component field(s) to {record.RelativePath}.";
            await ScanCoreAsync(record.Id);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SaveYamlAsync()
    {
        if (!CanEditSelected)
        {
            StatusText = EditLockMessage;
            return;
        }

        if (SelectedPrototype == null || _workspace == null)
            return;

        var record = SelectedPrototype;
        IsBusy = true;
        try
        {
            var service = new PrototypeEditService(_workspace);
            var result = await Task.Run(() => service.SaveYaml(record, YamlText, BackupDirectory));
            if (!result.Ok)
            {
                StatusText = "YAML not saved: " + (result.Error ?? "unknown error");
                return;
            }

            StatusText = $"Saved {record.RelativePath}.";
            await ScanCoreAsync(record.Id);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RefreshSelectedAsync()
    {
        if (SelectedPrototype == null)
            return;

        var record = SelectedPrototype;
        await LoadSelectedAsync(record);
        StatusText = $"Reloaded {record.Id} from disk.";
    }

    private void ReloadYaml()
    {
        if (SelectedPrototype == null)
            return;

        var record = SelectedPrototype;
        var text = _files.Read(record.FilePath);
        YamlText = text.Text;
        YamlStatus = $"Reloaded {record.RelativePath} from disk.";
    }

    public async Task CreateVariantAsync()
    {
        if (SelectedPrototype == null || _workspace == null || _scan == null)
            return;

        IsBusy = true;
        VariantStatus = string.Empty;
        try
        {
            var request = new VariantRequest
            {
                Source = SelectedPrototype,
                NewId = VariantId,
                Name = VariantName,
                Description = VariantDescription,
                Suffix = VariantSuffix,
                DestinationFile = VariantDestination,
                CopyTextures = VariantCopyTextures,
                NewRsiPath = VariantRsiPath,
            };

            var service = new PrototypeVariantService(_workspace, _scan);
            var result = await Task.Run(() => service.Create(request, BackupDirectory));
            if (!result.Ok)
            {
                VariantStatus = result.Error ?? "Variant creation failed.";
                StatusText = VariantStatus;
                return;
            }

            VariantStatus = $"Created {VariantId} in {Path.GetRelativePath(_workspace.RootPath, result.FilePath!)}"
                            + (result.NewRsiPath == null ? "." : $" with textures at {result.NewRsiPath}.");
            StatusText = VariantStatus;
            await ScanCoreAsync(VariantId);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OpenSelectedAsset()
    {
        var asset = SelectedAsset;
        if (asset == null)
        {
            StatusText = "Select a sprite reference first.";
            return;
        }

        if (!asset.Reference.PngExists || string.IsNullOrWhiteSpace(asset.Reference.PngPath))
        {
            StatusText = $"Cannot open {asset.Origin}: {asset.Status}.";
            return;
        }

        try
        {
            EditorLauncher.OpenFile(asset.Reference.PngPath);
            StatusText = $"Opened {Path.GetFileName(asset.Reference.PngPath)} in {EditorName}.";
        }
        catch (Exception ex)
        {
            StatusText = "Could not launch the image editor: " + ex.Message;
        }
    }

    private void OpenAllAssets()
    {
        var files = Assets
            .Where(asset => asset.Reference.PngExists)
            .Select(asset => asset.Reference.PngPath!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (files.Count == 0)
        {
            StatusText = "There are no existing PNG files to open for this prototype.";
            return;
        }

        try
        {
            EditorLauncher.OpenFiles(files);
            StatusText = $"Opened {files.Count} image(s) in {EditorName}.";
        }
        catch (Exception ex)
        {
            StatusText = "Could not launch the image editor: " + ex.Message;
        }
    }

    private void OpenRsiFolder()
    {
        var directory = SelectedAsset?.Reference.RsiDirectory;
        if (directory == null)
        {
            StatusText = "The selected sprite reference has no RSI directory.";
            return;
        }

        try
        {
            EditorLauncher.Reveal(directory);
            StatusText = "Opened RSI folder.";
        }
        catch (Exception ex)
        {
            StatusText = "Could not open the folder: " + ex.Message;
        }
    }

    private void OpenMeta()
    {
        var directory = SelectedAsset?.Reference.RsiDirectory;
        if (directory == null)
        {
            StatusText = "The selected sprite reference has no RSI directory.";
            return;
        }

        var meta = Path.Combine(directory, "meta.json");
        if (!File.Exists(meta))
        {
            StatusText = "meta.json was not found.";
            return;
        }

        try
        {
            EditorLauncher.OpenSystemDefault(meta);
            StatusText = "Opened meta.json with the system default handler.";
        }
        catch (Exception ex)
        {
            StatusText = "Could not open meta.json: " + ex.Message;
        }
    }

    private void OpenSourceFolder()
    {
        if (SelectedPrototype == null)
            return;

        try
        {
            EditorLauncher.Reveal(SelectedPrototype.FilePath);
            StatusText = "Opened the prototype folder.";
        }
        catch (Exception ex)
        {
            StatusText = "Could not open the prototype folder: " + ex.Message;
        }
    }

    private async Task RunLinterAsync()
    {
        if (_workspace == null)
            return;

        IsBusy = true;
        LinterOutput = "Running Content.YAMLLinter... this boots the server/client integration harness and can take a while.";
        StatusText = "Running Content.YAMLLinter...";
        try
        {
            var progress = new Progress<string>(message => StatusText = message);
            var result = await _linterRunner.RunAsync(_workspace, progress);
            LinterOutput = result.Output;
            if (!string.IsNullOrWhiteSpace(result.Error))
                LinterOutput += "\n" + result.Error;

            StatusText = result.Ok
                ? "Content.YAMLLinter passed."
                : $"Content.YAMLLinter failed (exit code {result.ExitCode}). See Validation tab.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string GetFieldValue(EffectiveComponent component, string field)
    {
        if (!component.Fields.TryGetValue(field, out var node))
            return string.Empty;

        if (node is YamlScalarNode scalar)
            return scalar.Value ?? string.Empty;

        if (node is YamlSequenceNode sequence)
        {
            return string.Join(", ", sequence.Children
                .OfType<YamlScalarNode>()
                .Select(child => child.Value)
                .Where(value => !string.IsNullOrWhiteSpace(value)));
        }

        return string.Empty;
    }

    public async Task DeleteSelectedPrototypeAsync()
    {
        if (_workspace == null || !CanDeleteSelected || SelectedPrototype == null)
            return;

        var record = SelectedPrototype;
        IsBusy = true;
        try
        {
            var service = new ManagedDeleteService(_workspace);
            var result = await Task.Run(() => service.DeleteEntity(record, BackupDirectory));
            if (!result.Ok)
            {
                StatusText = result.Error ?? "Could not delete the prototype.";
                return;
            }

            StatusText = $"Deleted {record.Id}" +
                         (result.FileDeleted ? " and removed its empty file." : ".");
            await ScanCoreAsync(null);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task DeleteSelectedMarkingAsync()
    {
        if (_workspace == null || !CanDeleteSelectedMarking || SelectedMarking == null)
            return;

        var record = SelectedMarking;
        IsBusy = true;
        try
        {
            var service = new ManagedDeleteService(_workspace);
            var result = await Task.Run(() => service.DeleteMarking(record, BackupDirectory));
            if (!result.Ok)
            {
                StatusText = result.Error ?? "Could not delete the marking.";
                return;
            }

            StatusText = $"Deleted marking {record.Id}" +
                         (result.FileDeleted ? " and removed its empty file." : ".");
            await ScanCoreAsync(null);
            SelectedCategory = Categories.First(category => category.IsMarkings);
            SelectedMarking = FilteredMarkings.FirstOrDefault();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public PaperworkEditorViewModel? CreatePaperworkEditor()
    {
        if (_workspace == null || _scan == null)
            return null;

        return new PaperworkEditorViewModel(
            _workspace,
            _scan,
            EditorLauncher,
            BackupDirectory,
            AdvancedUserMode);
    }

    public MarkingEditorViewModel? CreateMarkingEditor(MarkingRecord? selected = null)
    {
        if (_workspace == null || _scan == null)
            return null;

        var viewModel = new MarkingEditorViewModel(
            _workspace,
            _scan,
            EditorLauncher,
            BackupDirectory,
            AdvancedUserMode);

        if (selected != null)
        {
            var category = viewModel.Categories.FirstOrDefault(filter =>
                string.Equals(filter.Category, selected.Category, StringComparison.OrdinalIgnoreCase));
            if (category != null)
                viewModel.SelectedCategory = category;
            viewModel.SelectedMarking = viewModel.FilteredMarkings.FirstOrDefault(marking => marking.Id == selected.Id) ?? selected;
        }

        return viewModel;
    }

    public async Task CloneSelectedMarkingAsync()
    {
        if (_workspace == null || _scan == null || SelectedMarking == null)
            return;

        var source = SelectedMarking;
        var baseId = source.Id + "Variant";
        var id = baseId;
        var suffix = 2;
        while (_scan.MarkingsById.ContainsKey(id))
            id = baseId + suffix++;

        var destination = $"Resources/Prototypes/_PS/Markings/Generated/{id}.yml";
        IsBusy = true;
        try
        {
            var service = new MarkingEditService(_workspace, _scan);
            var result = await Task.Run(() => service.Clone(source, id, destination, BackupDirectory));
            if (!result.Ok)
            {
                StatusText = result.Error ?? "Could not clone marking.";
                return;
            }

            StatusText = $"Cloned {source.Id} as {id}.";
            await ScanCoreAsync(null);
            SelectedCategory = Categories.First(category => category.IsMarkings);
            SelectedMarking = FilteredMarkings.FirstOrDefault(marking => marking.Id == id);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RefreshCategoryCounts()
    {
        if (_scan == null)
            return;

        foreach (var filter in Categories)
        {
            filter.Count = filter.IsMarkings
                ? _scan.Markings.Count(marking => !ManagedOnly || marking.IsManaged)
                : filter.Category is { } category
                    ? _scan.Records.Count(record => record.Category == category && (!ManagedOnly || record.IsManaged))
                    : _scan.Records.Count(record => !ManagedOnly || record.IsManaged);
        }
    }

    private void NotifyEditPermissions()
    {
        OnPropertyChanged(nameof(CanEditSelected));
        OnPropertyChanged(nameof(IsSelectedReadOnly));
        OnPropertyChanged(nameof(ShowEditLock));
        OnPropertyChanged(nameof(EditLockMessage));
        SaveOverviewCommand.RaiseCanExecuteChanged();
        SaveQuickFieldsCommand.RaiseCanExecuteChanged();
        SaveYamlCommand.RaiseCanExecuteChanged();
    }

    private string? BackupDirectory => _settings.BackupsEnabled
        ? _settings.BackupDirectory ?? _settingsService.GetDefaultBackupDirectory()
        : null;

    private void SaveSettings()
    {
        _settings.ExternalEditorCommand = string.IsNullOrWhiteSpace(EditorCommand)
            ? null
            : EditorCommand.Trim();
        _settings.BackupDirectory = string.IsNullOrWhiteSpace(BackupDirectorySetting)
            ? null
            : BackupDirectorySetting.Trim();
        _settings.BackupsEnabled = BackupsEnabled;
        _settings.AdvancedUserMode = AdvancedUserMode;
        _settings.CopyTexturesByDefault = CopyTexturesByDefault;
        _settingsService.Save(_settings);

        EditorLauncher.ConfiguredCommand = _settings.ExternalEditorCommand;
        EditorName = EditorLauncher.Detect().Name;
        NotifyEditPermissions();
        StatusText = $"Settings saved. External editor: {EditorName}.";
    }

    private void ClearDetails()
    {
        DetailName = string.Empty;
        DetailId = string.Empty;
        DetailCategory = string.Empty;
        DetailParents = string.Empty;
        DetailFile = string.Empty;
        DetailLine = string.Empty;
        DetailComponents = string.Empty;
        DetailWarnings = string.Empty;
        DetailIsManaged = false;
        DetailManagedLabel = string.Empty;
        OverviewName = string.Empty;
        OverviewDescription = string.Empty;
        OverviewSuffix = string.Empty;
        YamlText = string.Empty;
        YamlStatus = string.Empty;
        QuickFields = Array.Empty<ComponentFieldViewModel>();
        AssetSummary = string.Empty;
        ResultSummary = "No prototypes loaded.";
        SelectedAsset = null;
        VariantStatus = string.Empty;
    }

    private void DisposeAssets()
    {
        var oldAssets = _assets;
        Assets = Array.Empty<AssetReferenceViewModel>();
        foreach (var asset in oldAssets)
            asset.Dispose();
        SelectedAsset = null;
    }

    public void Dispose()
    {
        DisposeAssets();
        _entityPreview?.Dispose();
    }
}
