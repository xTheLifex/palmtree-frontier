using Avalonia.Controls;
using Avalonia.Media;
using PrototypeStudio.App.Services;
using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.App.ViewModels;

public sealed class PaperworkEditorViewModel : ObservableObject, IDisposable
{
    private readonly WorkspaceInfo _workspace;
    private PrototypeScanResult _scan;
    private readonly ExternalEditorLauncher _editorLauncher;
    private readonly string? _backupDirectory;
    private readonly bool _advancedUserMode;
    private readonly PaperPreviewRenderer _previewRenderer;
    private PaperScanResult? _paperScan;
    private IReadOnlyList<PaperRecord> _all = Array.Empty<PaperRecord>();
    private IReadOnlyList<PaperRecord> _filteredPapers = Array.Empty<PaperRecord>();
    private PaperRecord? _selectedPaper;
    private string _searchText = string.Empty;
    private string _contentText = string.Empty;
    private string _statusText = "Scanning paper prototypes...";
    private string _saveStatus = string.Empty;
    private string _cloneStatus = string.Empty;
    private string _cloneId = string.Empty;
    private string _cloneName = string.Empty;
    private string _cloneDestination = string.Empty;
    private string _paperId = string.Empty;
    private string _paperName = string.Empty;
    private string _paperGroup = string.Empty;
    private string _paperFile = string.Empty;
    private string _paperDetails = string.Empty;
    private string _paperManagedLabel = string.Empty;
    private string _paperContentSource = string.Empty;
    private string _previewStatus = "Select a paper template.";
    private string _paperCountSummary = "No paper prototypes loaded.";
    private bool _paperIsManaged;
    private bool _templatesOnly = true;
    private bool _managedOnly;
    private bool _isBusy;
    private Control? _previewControl;

    public PaperworkEditorViewModel(
        WorkspaceInfo workspace,
        PrototypeScanResult scan,
        ExternalEditorLauncher? editorLauncher = null,
        string? backupDirectory = null,
        bool advancedUserMode = false)
    {
        _workspace = workspace;
        _scan = scan;
        _editorLauncher = editorLauncher ?? new ExternalEditorLauncher();
        _backupDirectory = backupDirectory;
        _advancedUserMode = advancedUserMode;
        _previewRenderer = new PaperPreviewRenderer(workspace);

        SaveContentCommand = new AsyncRelayCommand(SaveContentAsync, () => CanEditSelected);
        ClonePaperCommand = new AsyncRelayCommand(ClonePaperAsync, () => CanCloneSelected);
        ReloadPapersCommand = new AsyncRelayCommand(() => ReloadAsync(SelectedPaper?.Id, rescanPrototypes: true));
        ReloadSelectedCommand = new AsyncRelayCommand(() => ReloadAsync(SelectedPaper?.Id, rescanPrototypes: true));
        OpenSourceFolderCommand = new RelayCommand(OpenSourceFolder);
    }

    public AsyncRelayCommand SaveContentCommand { get; }
    public AsyncRelayCommand ClonePaperCommand { get; }
    public AsyncRelayCommand ReloadPapersCommand { get; }
    public AsyncRelayCommand ReloadSelectedCommand { get; }
    public RelayCommand OpenSourceFolderCommand { get; }

    public IReadOnlyList<PaperRecord> FilteredPapers
    {
        get => _filteredPapers;
        private set => SetProperty(ref _filteredPapers, value);
    }

    public PaperRecord? SelectedPaper
    {
        get => _selectedPaper;
        set
        {
            if (!SetProperty(ref _selectedPaper, value))
                return;

            PaperId = value?.Id ?? string.Empty;
            PaperName = value?.DisplayName ?? string.Empty;
            PaperGroup = value?.Group ?? string.Empty;
            PaperFile = value?.RelativePath ?? string.Empty;
            PaperDetails = value?.Details ?? string.Empty;
            PaperIsManaged = value?.IsManaged == true;
            PaperManagedLabel = value?.ManagedLabel ?? string.Empty;
            PaperContentSource = value?.ContentSourceLabel ?? string.Empty;
            ContentText = value?.Content ?? string.Empty;
            SaveStatus = string.Empty;
            CloneStatus = string.Empty;

            if (value != null)
            {
                CloneId = MakeUniqueId(value.Id + "Variant");
                CloneName = value.DisplayName + " variant";
                CloneDestination = DefaultCloneDestination(CloneId);
                StatusText = $"Selected {value.DisplayName}.";
            }
            else
            {
                CloneId = string.Empty;
                CloneName = string.Empty;
                CloneDestination = string.Empty;
                StatusText = "No paper prototype selected.";
            }

            NotifyPermissions();
            RenderPreview();
        }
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

    public bool TemplatesOnly
    {
        get => _templatesOnly;
        set
        {
            if (SetProperty(ref _templatesOnly, value))
                ApplyFilter();
        }
    }

    public bool ManagedOnly
    {
        get => _managedOnly;
        set
        {
            if (SetProperty(ref _managedOnly, value))
                ApplyFilter();
        }
    }

    public string ContentText
    {
        get => _contentText;
        set
        {
            if (!SetProperty(ref _contentText, value))
                return;

            OnPropertyChanged(nameof(ContentSummary));
            RenderPreview();
        }
    }

    public Control? PreviewControl
    {
        get => _previewControl;
        private set => SetProperty(ref _previewControl, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string SaveStatus
    {
        get => _saveStatus;
        private set => SetProperty(ref _saveStatus, value);
    }

    public string CloneStatus
    {
        get => _cloneStatus;
        private set => SetProperty(ref _cloneStatus, value);
    }

    public string CloneId
    {
        get => _cloneId;
        set
        {
            var previous = _cloneId;
            if (!SetProperty(ref _cloneId, value))
                return;

            if (string.IsNullOrWhiteSpace(_cloneDestination) ||
                string.Equals(_cloneDestination, DefaultCloneDestination(previous), StringComparison.Ordinal))
            {
                CloneDestination = DefaultCloneDestination(value.Trim());
            }
        }
    }

    public string CloneName { get => _cloneName; set => SetProperty(ref _cloneName, value); }
    public string CloneDestination { get => _cloneDestination; set => SetProperty(ref _cloneDestination, value); }

    public string PaperId { get => _paperId; private set => SetProperty(ref _paperId, value); }
    public string PaperName { get => _paperName; private set => SetProperty(ref _paperName, value); }
    public string PaperGroup { get => _paperGroup; private set => SetProperty(ref _paperGroup, value); }
    public string PaperFile { get => _paperFile; private set => SetProperty(ref _paperFile, value); }
    public string PaperDetails { get => _paperDetails; private set => SetProperty(ref _paperDetails, value); }
    public bool PaperIsManaged { get => _paperIsManaged; private set => SetProperty(ref _paperIsManaged, value); }
    public string PaperManagedLabel { get => _paperManagedLabel; private set => SetProperty(ref _paperManagedLabel, value); }
    public string PaperContentSource { get => _paperContentSource; private set => SetProperty(ref _paperContentSource, value); }
    public string PreviewStatus { get => _previewStatus; private set => SetProperty(ref _previewStatus, value); }
    public string PaperCountSummary { get => _paperCountSummary; private set => SetProperty(ref _paperCountSummary, value); }
    public string ContentSummary => $"{ContentText.Length:N0} chars · {CountForms(ContentText)} form field(s)";
    public bool HasNoPapers => _paperScan != null && FilteredPapers.Count == 0;

    public bool CanEditSelected => SelectedPaper != null &&
                                   (_advancedUserMode || SelectedPaper.IsManaged);
    public bool CanCloneSelected => SelectedPaper != null;
    public bool IsContentReadOnly => !CanEditSelected;
    public bool ShowEditLock => SelectedPaper != null && !CanEditSelected;
    public string EditLockMessage => ShowEditLock
        ? "This paper is manually maintained and does not carry the Prototype Studio managed marker. Clone it as a managed paper, or enable Advanced user mode in Settings and reopen the Paperwork Editor."
        : string.Empty;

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

    public async Task InitializeAsync()
    {
        if (_paperScan != null)
            return;

        await ReloadAsync(null, rescanPrototypes: true);
    }

    public async Task ReloadAsync(string? preserveId, bool rescanPrototypes = true)
    {
        IsBusy = true;
        StatusText = "Scanning paper prototypes...";
        try
        {
            var progress = new Progress<string>(message => StatusText = message);
            if (rescanPrototypes)
            {
                var workspace = _workspace;
                _scan = await Task.Run(() => PrototypeScanner.Scan(workspace, progress));
            }

            var result = await Task.Run(() => PaperScanner.Scan(_workspace, _scan, progress));
            _paperScan = result;
            _all = result.Papers;
            ApplyFilter();

            if (!string.IsNullOrWhiteSpace(preserveId) &&
                result.PapersById.TryGetValue(preserveId, out var preserved))
            {
                SelectedPaper = FilteredPapers.FirstOrDefault(paper => paper.Id == preserveId) ?? preserved;
            }

            StatusText = $"Loaded {result.Papers.Count:N0} paper prototypes in {result.Elapsed.TotalSeconds:0.0}s.";
        }
        catch (Exception ex)
        {
            StatusText = "Could not scan paperwork: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplyFilter()
    {
        IEnumerable<PaperRecord> query = _all;
        if (TemplatesOnly)
            query = query.Where(paper => paper.HasContent);
        if (ManagedOnly)
            query = query.Where(paper => paper.IsManaged);

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var search = SearchText.Trim();
            query = query.Where(paper =>
                paper.Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                paper.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                paper.Group.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                paper.Content.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        FilteredPapers = query
            .OrderBy(paper => paper.Group, StringComparer.OrdinalIgnoreCase)
            .ThenBy(paper => paper.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(paper => paper.Id, StringComparer.Ordinal)
            .ToList();

        PaperCountSummary = _paperScan == null
            ? "No paper prototypes loaded."
            : $"{FilteredPapers.Count:N0} shown · {_all.Count:N0} paper prototypes";
        OnPropertyChanged(nameof(HasNoPapers));

        if (SelectedPaper == null || !FilteredPapers.Contains(SelectedPaper))
            SelectedPaper = FilteredPapers.FirstOrDefault();
    }

    public async Task SaveContentAsync()
    {
        if (!CanEditSelected)
        {
            SaveStatus = EditLockMessage;
            return;
        }

        if (SelectedPaper == null)
            return;

        var paper = SelectedPaper;
        IsBusy = true;
        SaveStatus = "Saving paper content...";
        try
        {
            var service = new PaperEditService(_workspace);
            var result = await Task.Run(() =>
                service.SaveContent(paper, ContentText, _advancedUserMode, _backupDirectory));

            if (!result.Ok)
            {
                SaveStatus = result.Error ?? "Could not save the paper.";
                StatusText = SaveStatus;
                return;
            }

            paper.Content = ContentText;
            paper.ContentIsLocal = true;
            PaperContentSource = paper.ContentSourceLabel;
            PaperDetails = paper.Details;
            SaveStatus = !result.Changed
                ? "No changes to save."
                : result.BackupPath == null
                    ? $"Saved {paper.RelativePath}."
                    : $"Saved {paper.RelativePath} (backup: {result.BackupPath}).";
            StatusText = SaveStatus;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ClonePaperAsync()
    {
        if (SelectedPaper == null)
            return;

        var source = SelectedPaper;
        var id = CloneId.Trim();
        if (string.IsNullOrWhiteSpace(id))
        {
            CloneStatus = "Enter an ID for the cloned paper.";
            return;
        }

        if (_paperScan?.PapersById.ContainsKey(id) == true || _scan.ById.ContainsKey(id))
        {
            CloneStatus = $"A prototype with id '{id}' already exists.";
            return;
        }

        IsBusy = true;
        CloneStatus = "Creating managed paper...";
        try
        {
            var service = new PaperEditService(_workspace);
            var result = await Task.Run(() => service.Clone(
                source,
                id,
                CloneName,
                ContentText,
                CloneDestination,
                _backupDirectory));

            if (!result.Ok)
            {
                CloneStatus = result.Error ?? "Could not clone the paper.";
                StatusText = CloneStatus;
                return;
            }

            var message = $"Created {id} in {Path.GetRelativePath(_workspace.RootPath, result.FilePath!)}.";
            StatusText = message;
            await ReloadAsync(id, rescanPrototypes: true);
            CloneStatus = message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OpenSourceFolder()
    {
        if (SelectedPaper == null)
            return;

        try
        {
            _editorLauncher.Reveal(SelectedPaper.FilePath);
            StatusText = "Opened the paper prototype folder.";
        }
        catch (Exception ex)
        {
            StatusText = "Could not open the folder: " + ex.Message;
        }
    }

    private void RenderPreview()
    {
        if (SelectedPaper == null)
        {
            PreviewControl = null;
            PreviewStatus = "Select a paper template.";
            return;
        }

        try
        {
            PreviewControl = _previewRenderer.Build(SelectedPaper, ContentText);
            PreviewStatus = $"{SelectedPaper.DisplayName} · live preview";
        }
        catch (Exception ex)
        {
            PreviewControl = new TextBlock
            {
                Text = "Preview failed: " + ex.Message,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.Parse("#FF8080")),
                Margin = new Avalonia.Thickness(20),
            };
            PreviewStatus = "Preview failed.";
        }
    }

    private void NotifyPermissions()
    {
        OnPropertyChanged(nameof(CanEditSelected));
        OnPropertyChanged(nameof(IsContentReadOnly));
        OnPropertyChanged(nameof(ShowEditLock));
        OnPropertyChanged(nameof(EditLockMessage));
        OnPropertyChanged(nameof(CanCloneSelected));
        SaveContentCommand.RaiseCanExecuteChanged();
        ClonePaperCommand.RaiseCanExecuteChanged();
    }

    private string MakeUniqueId(string baseId)
    {
        var id = baseId;
        var suffix = 2;
        while (_scan.ById.ContainsKey(id) || _paperScan?.PapersById.ContainsKey(id) == true)
            id = baseId + suffix++;
        return id;
    }

    private static string DefaultCloneDestination(string id)
    {
        return string.IsNullOrWhiteSpace(id)
            ? "Resources/Prototypes/_PS/Paperwork/Generated/NewPaper.yml"
            : $"Resources/Prototypes/_PS/Paperwork/Generated/{id.Trim()}.yml";
    }

    private static int CountForms(string text)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf("[form]", index, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            count++;
            index += "[form]".Length;
        }

        return count;
    }

    public void Dispose()
    {
        PreviewControl = null;
    }
}
