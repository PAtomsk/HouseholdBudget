using System.Windows;
using System.Windows.Input;

namespace HouseholdBudget.Views;

public partial class ShortcutsWindow : Window
{
    public record ShortcutItem(string Keys, string Action);

    public ShortcutsWindow()
    {
        InitializeComponent();

        ShortcutGrid.ItemsSource = new List<ShortcutItem>
        {
            new("MAIN WINDOW", ""),
            new("Ctrl+N  /  Insert", "Add entry"),
            new("Enter  /  F2", "Edit selected entry"),
            new("Delete", "Delete selected entry"),
            new("Ctrl+B", "Enter account balance"),
            new("Ctrl+R", "Recurring payments"),
            new("Ctrl+K", "Categories"),
            new("Ctrl+P", "Switch profile"),
            new("Ctrl+Left / Right", "Previous / next month"),
            new("Ctrl+T", "Current month"),
            new("F5", "Refresh the list"),
            new("F1", "This list"),
            new("", ""),
            new("RECURRING PAYMENTS", ""),
            new("Ctrl+N  /  Insert", "Add payment"),
            new("Enter  /  F2", "Edit selected payment"),
            new("Delete", "Delete selected payment"),
            new("Ctrl+H", "Show / hide history (all versions)"),
            new("Ctrl+E", "Show / hide ended payments"),
            new("", ""),
            new("EVERYWHERE", ""),
            new("Esc", "Close window / cancel"),
            new("Enter", "Save (in dialogs), open (in profile list)"),
        };

        Loaded += (_, _) => ShortcutGrid.Focus();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Escape or Key.F1)
        {
            Close();
            e.Handled = true;
        }
    }
}