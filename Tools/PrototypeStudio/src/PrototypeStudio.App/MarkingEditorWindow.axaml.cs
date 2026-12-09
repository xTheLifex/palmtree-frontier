using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PrototypeStudio.App.ViewModels;

namespace PrototypeStudio.App;

public partial class MarkingEditorWindow : Window
{
    public MarkingEditorWindow()
    {
        InitializeComponent();
        Closed += (_, _) => (DataContext as MarkingEditorViewModel)?.Dispose();
    }

    private async void ImportProfile_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MarkingEditorViewModel viewModel)
            return;

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import character YAML as reference",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Character YAML")
                {
                    Patterns = new[] { "*.yml", "*.yaml" },
                },
            },
        });

        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(path))
            viewModel.LoadReference(path);
    }

    private async void DeleteMarking_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MarkingEditorViewModel viewModel ||
            !viewModel.CanDeleteSelected ||
            viewModel.SelectedMarking == null)
        {
            return;
        }

        var record = viewModel.SelectedMarking;
        var confirm = new ConfirmDeleteWindow(
            "Delete managed marking?",
            $"Delete the managed marking '{record.Id}'? This removes its YAML block; if it is the only prototype in the file, the file is deleted.");
        if (await confirm.ShowDialog<bool>(this))
            await viewModel.DeleteSelectedAsync();
    }

    private void EditSprite_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MarkingEditorViewModel viewModel)
            return;

        var pixelEditor = viewModel.CreatePixelEditor();
        if (pixelEditor == null)
            return;

        var window = new MarkingPixelEditorWindow
        {
            DataContext = pixelEditor,
        };
        window.Closed += (_, _) => viewModel.RefreshPreview();
        window.Show(this);
    }
}
