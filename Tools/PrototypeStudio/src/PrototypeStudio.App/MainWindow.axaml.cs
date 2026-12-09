using Avalonia.Controls;
using Avalonia.Interactivity;
using PrototypeStudio.App.ViewModels;

namespace PrototypeStudio.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void OpenPaperworkEditor_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel ||
            viewModel.Workspace == null ||
            viewModel.Scan == null)
        {
            return;
        }

        var editorViewModel = viewModel.CreatePaperworkEditor();
        if (editorViewModel == null)
            return;

        var window = new PaperworkEditorWindow
        {
            DataContext = editorViewModel,
        };
        window.Show(this);
    }

    private void OpenMarkingEditor_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel ||
            viewModel.Workspace == null ||
            viewModel.Scan == null)
        {
            return;
        }

        var editorViewModel = viewModel.CreateMarkingEditor();
        if (editorViewModel == null)
            return;

        var window = new MarkingEditorWindow
        {
            DataContext = editorViewModel,
        };
        window.Show(this);
    }

    private async void DeleteSelectedPrototype_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel ||
            !viewModel.CanDeleteSelected ||
            viewModel.SelectedPrototype == null)
        {
            return;
        }

        var record = viewModel.SelectedPrototype;
        var confirm = new ConfirmDeleteWindow(
            "Delete managed prototype?",
            $"Delete the managed prototype '{record.Id}'? This removes its YAML block; if it is the only prototype in the file, the file is deleted.");
        if (await confirm.ShowDialog<bool>(this))
            await viewModel.DeleteSelectedPrototypeAsync();
    }

    private async void DeleteSelectedMarking_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel ||
            !viewModel.CanDeleteSelectedMarking ||
            viewModel.SelectedMarking == null)
        {
            return;
        }

        var record = viewModel.SelectedMarking;
        var confirm = new ConfirmDeleteWindow(
            "Delete managed marking?",
            $"Delete the managed marking '{record.Id}'? This removes its YAML block; if it is the only prototype in the file, the file is deleted.");
        if (await confirm.ShowDialog<bool>(this))
            await viewModel.DeleteSelectedMarkingAsync();
    }

    private void OpenSelectedMarking_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        var editorViewModel = viewModel.CreateMarkingEditor(viewModel.SelectedMarking);
        if (editorViewModel == null)
            return;

        var window = new MarkingEditorWindow
        {
            DataContext = editorViewModel,
        };
        window.Show(this);
    }
}
