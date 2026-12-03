using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HouseholdBudget.Data;
using HouseholdBudget.Models;
using HouseholdBudget.Views;

namespace HouseholdBudget;

public partial class MainWindow : Window
{
    private readonly CategoryRepository _categories;
    private readonly EntryRepository _entries;
    private readonly CheckpointRepository _checkpoints;
    private readonly RecurringRepository _recurring;

    public MainWindow(string profilePath)
    {
        InitializeComponent();

        var db = new Database(profilePath);
        db.Initialize();

        Title = $"Household Budget - {System.IO.Path.GetFileNameWithoutExtension(profilePath)}";

        _categories = new CategoryRepository(db);
        _entries = new EntryRepository(db);
        _checkpoints = new CheckpointRepository(db);
        _recurring = new RecurringRepository(db);

        // Create entries for payments that came due since the app last ran
        _recurring.GenerateDue(DateTime.Today);

        GoToMonth(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));
        RefreshLastUpdated();

        Loaded += (_, _) => EntriesGrid.Focus();
    }

    // Reloads the list. Keeps the selection (or the same row position) so keyboard use stays smooth.
    private void Refresh(int? selectId = null, bool focusGrid = false)
    {
        if (FromPicker.SelectedDate is not DateTime from || ToPicker.SelectedDate is not DateTime to)
            return;

        var index = EntriesGrid.SelectedIndex;
        var list = _entries.GetBetween(from, to);
        EntriesGrid.ItemsSource = list;
        if (list.Count == 0) return;

        var match = selectId == null ? null : list.FirstOrDefault(x => x.Id == selectId);
        EntriesGrid.SelectedItem = match ?? list[Math.Clamp(index, 0, list.Count - 1)];
        EntriesGrid.ScrollIntoView(EntriesGrid.SelectedItem);

        if (focusGrid) EntriesGrid.Focus();
    }

    private void RefreshLastUpdated()
    {
        var latest = _checkpoints.GetLatest();
        LastUpdatedText.Text = latest == null
            ? "Account balance: not entered yet"
            : $"Account balance: {latest.Balance:N2} zł - last updated on {latest.Date:yyyy-MM-dd}";
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e) => Refresh();

    // ---- Month navigation ----

    private void GoToMonth(DateTime firstOfMonth)
    {
        ToPicker.SelectedDate = firstOfMonth.AddMonths(1).AddDays(-1);
        FromPicker.SelectedDate = firstOfMonth;
    }

    private void ShiftMonth(int months)
    {
        var basis = FromPicker.SelectedDate ?? DateTime.Today;
        GoToMonth(new DateTime(basis.Year, basis.Month, 1).AddMonths(months));
    }

    // ---- Actions (used by both the buttons and the keyboard) ----

    private void AddEntry()
    {
        var dialog = new EntryWindow(_categories.GetAll(), null) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            var id = _entries.Add(dialog.Result);
            Refresh(id, true);
        }
    }

    private void EditEntry()
    {
        if (EntriesGrid.SelectedItem is not Entry selected)
        {
            MessageBox.Show("Select an entry in the list first.");
            return;
        }

        var dialog = new EntryWindow(_categories.GetAll(), selected) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _entries.Update(dialog.Result);
            Refresh(dialog.Result.Id, true);
        }
    }

    private void DeleteEntry()
    {
        if (EntriesGrid.SelectedItem is not Entry selected)
        {
            MessageBox.Show("Select an entry in the list first.");
            return;
        }

        var answer = MessageBox.Show(
            $"Delete {selected.Amount:N2} zł ({selected.CategoryName}) from {selected.Date:yyyy-MM-dd}?",
            "Confirm delete", MessageBoxButton.YesNo);

        if (answer == MessageBoxResult.Yes)
        {
            _entries.Delete(selected.Id);
            Refresh(null, true);   // selects the row that moved up into the same position
        }
    }

    private void EnterBalance()
    {
        var dialog = new BalanceWindow { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _checkpoints.Add(dialog.Result);
            RefreshLastUpdated();
        }
    }

    private void OpenCategories() => new CategoriesWindow(_categories) { Owner = this }.ShowDialog();

    private void OpenRecurring()
    {
        var window = new RulesWindow(_recurring, _categories) { Owner = this };
        window.ShowDialog();
        if (window.Changed) Refresh();
    }

    private void SwitchProfile()
    {
        var dialog = new ProfileWindow { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            var next = new MainWindow(dialog.SelectedPath);
            Application.Current.MainWindow = next;   // so closing this window doesn't end the app
            next.Show();
            Close();
        }
    }

    private void ShowShortcuts() => new ShortcutsWindow { Owner = this }.ShowDialog();

    // ---- Button handlers ----

    private void AddEntry_Click(object sender, RoutedEventArgs e) => AddEntry();
    private void EditEntry_Click(object sender, RoutedEventArgs e) => EditEntry();
    private void DeleteEntry_Click(object sender, RoutedEventArgs e) => DeleteEntry();
    private void EnterBalance_Click(object sender, RoutedEventArgs e) => EnterBalance();
    private void Categories_Click(object sender, RoutedEventArgs e) => OpenCategories();
    private void Recurring_Click(object sender, RoutedEventArgs e) => OpenRecurring();
    private void SwitchProfile_Click(object sender, RoutedEventArgs e) => SwitchProfile();
    private void Shortcuts_Click(object sender, RoutedEventArgs e) => ShowShortcuts();

    // ---- Keyboard ----

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        var gridFocused = EntriesGrid.IsKeyboardFocusWithin;

        // Delete, Enter and Insert only act when the list has focus, so typing in a date box can't trigger them
        if ((ctrl && e.Key == Key.N) || (gridFocused && e.Key == Key.Insert)) AddEntry();
        else if (e.Key == Key.F2 || (gridFocused && e.Key == Key.Enter)) EditEntry();
        else if (gridFocused && e.Key == Key.Delete) DeleteEntry();
        else if (ctrl && e.Key == Key.B) EnterBalance();
        else if (ctrl && e.Key == Key.R) OpenRecurring();
        else if (ctrl && e.Key == Key.K) OpenCategories();
        else if (ctrl && e.Key == Key.P) SwitchProfile();
        else if (ctrl && e.Key == Key.Left) ShiftMonth(-1);
        else if (ctrl && e.Key == Key.Right) ShiftMonth(1);
        else if (ctrl && e.Key == Key.T) GoToMonth(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));
        else if (e.Key == Key.F5) Refresh();
        else if (e.Key == Key.F1) ShowShortcuts();
        else return;

        e.Handled = true;   // tells WPF the key was used, so the focused control doesn't also react
    }
}