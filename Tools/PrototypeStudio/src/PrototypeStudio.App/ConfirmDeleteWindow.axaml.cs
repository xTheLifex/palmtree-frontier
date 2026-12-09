using Avalonia.Controls;
using Avalonia.Interactivity;

namespace PrototypeStudio.App;

public partial class ConfirmDeleteWindow : Window
{
    public ConfirmDeleteWindow()
    {
        InitializeComponent();
    }

    public ConfirmDeleteWindow(string title, string message) : this()
    {
        Title = title;
        MessageText.Text = message;
    }

    private void Delete_Click(object? sender, RoutedEventArgs e) => Close(true);

    private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(false);
}
