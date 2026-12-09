using Avalonia.Controls;
using PrototypeStudio.App.ViewModels;

namespace PrototypeStudio.App;

public partial class PaperworkEditorWindow : Window
{
    public PaperworkEditorWindow()
    {
        InitializeComponent();
        Opened += async (_, _) =>
        {
            if (DataContext is PaperworkEditorViewModel viewModel)
                await viewModel.InitializeAsync();
        };
        Closed += (_, _) => (DataContext as PaperworkEditorViewModel)?.Dispose();
    }
}
