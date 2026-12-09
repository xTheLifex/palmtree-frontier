using Avalonia.Controls;
using PrototypeStudio.App.Controls;
using PrototypeStudio.App.ViewModels;

namespace PrototypeStudio.App;

public partial class MarkingPixelEditorWindow : Window
{
    public MarkingPixelEditorWindow()
    {
        InitializeComponent();
        var surface = this.FindControl<PixelCanvas>("PixelSurface");
        if (surface != null)
            surface.PixelPainted += Surface_PixelPainted;

        Closed += (_, _) => (DataContext as MarkingPixelEditorViewModel)?.Dispose();
    }

    private void Surface_PixelPainted(object? sender, PixelPaintEventArgs e)
    {
        if (DataContext is MarkingPixelEditorViewModel viewModel)
            viewModel.Paint(e.X, e.Y, e.Erase || viewModel.Erase);
    }
}
