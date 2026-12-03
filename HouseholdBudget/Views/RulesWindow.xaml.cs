using System.Windows;
using System.Windows.Input;
using HouseholdBudget.Data;
using HouseholdBudget.Models;

namespace HouseholdBudget.Views;

public partial class RulesWindow : Window
{
    // One row of the list: either a whole payment (showing its current version) or a single version
    public class RuleRow
    {
        public RecurringRule Rule { get; init; } = new();
        public List<RecurringRule> Versions { get; init; } = new();
        public string Name => Rule.Name;
        public decimal Amount => Rule.Amount;
        public string CategoryName => Rule.CategoryName;
        public string ScheduleText => Rule.ScheduleText;
        public DateTime From { get; init; }
        public DateTime? To { get; init; }
        public string Status { get; init; } = "";
    }

    private readonly RecurringRepository _rules;
    private readonly CategoryRepository _categories;

    // The main window checks this to know whether to refresh its entry list
    public bool Changed { get; private set; }

    public RulesWindow(RecurringRepository rules, CategoryRepository categories)
    {
        InitializeComponent();
        _rules = rules;
        _categories = categories;
        Reload();
        Loaded += (_, _) => RulesGrid.Focus();
    }

    private static string StatusOf(RecurringRule v, DateTime today) =>
        v.ValidTo is DateTime end && end.Date < today ? "Ended"
        : v.ValidFrom.Date > today ? "Upcoming"
        : "Active";

    private void Reload()
    {
        var today = DateTime.Today;
        var showEnded = ShowEndedCheck.IsChecked == true;
        var history = ShowHistoryCheck.IsChecked == true;

        var keepGroup = (RulesGrid.SelectedItem as RuleRow)?.Rule.GroupId;
        var keepIndex = RulesGrid.SelectedIndex;

        var rows = new List<RuleRow>();
        foreach (var group in _rules.GetAll().GroupBy(r => r.GroupId))
        {
            var versions = group.OrderBy(v => v.ValidFrom).ToList();
            var paymentEnd = versions[^1].ValidTo;
            var ended = paymentEnd is DateTime e && e.Date < today;
            if (ended && !showEnded) continue;

            if (history)
            {
                foreach (var v in versions)
                    rows.Add(new RuleRow
                    {
                        Rule = v,
                        Versions = versions,
                        From = v.ValidFrom,
                        To = v.ValidTo,
                        Status = StatusOf(v, today)
                    });
            }
            else
            {
                // current version = the latest one that has already started
                var current = versions.LastOrDefault(v => v.ValidFrom.Date <= today) ?? versions[0];
                var status = ended ? "Ended" : versions[0].ValidFrom.Date > today ? "Upcoming" : "Active";

                var next = versions.FirstOrDefault(v => v.ValidFrom.Date > today);
                if (status == "Active" && next != null)
                    status += $" (changes {next.ValidFrom:yyyy-MM-dd})";

                rows.Add(new RuleRow
                {
                    Rule = current,
                    Versions = versions,
                    From = versions[0].ValidFrom,
                    To = paymentEnd,
                    Status = status
                });
            }
        }

        var ordered = rows.OrderBy(r => r.Name).ThenBy(r => r.From).ToList();
        RulesGrid.ItemsSource = ordered;
        if (ordered.Count > 0)
        {
            RulesGrid.SelectedItem = ordered.FirstOrDefault(r => r.Rule.GroupId == keepGroup)
                                     ?? ordered[Math.Clamp(keepIndex, 0, ordered.Count - 1)];
            RulesGrid.ScrollIntoView(RulesGrid.SelectedItem);
        }
    }

    private void Options_Changed(object sender, RoutedEventArgs e) => Reload();

    private void AfterChange()
    {
        _rules.GenerateDue(DateTime.Today);   // create anything that is now due
        Changed = true;
        Reload();
        RulesGrid.Focus();
    }

    private void AddRule()
    {
        var dialog = new RuleWindow(_categories.GetAll(), null) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        _rules.Add(dialog.Result);
        AfterChange();
    }

    private void EditRule()
    {
        if (RulesGrid.SelectedItem is not RuleRow row)
        {
            MessageBox.Show("Select a rule first.");
            return;
        }
        var selected = row.Rule;

        var dialog = new RuleWindow(_categories.GetAll(), selected, row.Versions) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        var edited = dialog.Result;

        if (dialog.ChangeFromDate)
        {
            var effective = dialog.EffectiveDate;
            var replaced = _rules.CountPaymentEntries(selected.GroupId, effective);
            var laterVersions = row.Versions.Count(v => v.ValidFrom.Date > effective.Date);

            if (replaced > 0 || laterVersions > 0)
            {
                var text = $"This will replace {replaced} entr{(replaced == 1 ? "y" : "ies")} already created on or after {effective:yyyy-MM-dd}";
                if (laterVersions > 0)
                    text += $" and remove {laterVersions} later version{(laterVersions == 1 ? "" : "s")} of this payment";
                text += ". Any manual edits to those entries will be lost. Continue?";

                if (MessageBox.Show(text, "Confirm change", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            }
            _rules.ChangeFrom(selected.GroupId, edited, effective);
        }
        else
        {
            var scheduleChanged = edited.ScheduleType != selected.ScheduleType
                || edited.Every != selected.Every
                || edited.DayOfMonth != selected.DayOfMonth
                || edited.AnchorDate.Date != selected.AnchorDate.Date;
            var startChanged = edited.ValidFrom.Date != selected.ValidFrom.Date;
            var fieldsChanged = scheduleChanged || edited.Amount != selected.Amount
                || edited.CategoryId != selected.CategoryId || edited.Name != selected.Name;

            var apply = false;
            var total = _rules.CountEntries(selected.Id);

            if (startChanged)
            {
                var answer = MessageBox.Show(
                    $"Moving the start date recreates this version's {total} existing entr{(total == 1 ? "y" : "ies")} " +
                    "and the previous version's entries near the changed date. Manual edits to them will be lost. Continue?",
                    "Confirm change", MessageBoxButton.YesNo);
                if (answer != MessageBoxResult.Yes) return;
                apply = true;
            }
            else if (fieldsChanged && total > 0)
            {
                var what = scheduleChanged
                    ? "Because the schedule changed, YES deletes them and creates new ones on the new dates."
                    : "YES updates their amount, category and note.";
                var answer = MessageBox.Show(
                    $"This version has already created {total} entr{(total == 1 ? "y" : "ies")}.\n\n{what}\n" +
                    "NO changes only the rule and leaves existing entries as they are.",
                    "Update existing entries?", MessageBoxButton.YesNoCancel);
                if (answer == MessageBoxResult.Cancel) return;
                apply = answer == MessageBoxResult.Yes;
            }

            _rules.FixVersion(edited, apply);
        }

        AfterChange();
    }

    private void DeleteRule()
    {
        if (RulesGrid.SelectedItem is not RuleRow row)
        {
            MessageBox.Show("Select a rule first.");
            return;
        }

        var answer = MessageBox.Show(
            $"Delete the whole payment \"{row.Rule.Name}\" (all {row.Versions.Count} version(s))?\n\n" +
            "Entries it already created stay in your list. " +
            "To stop a payment but keep it tidy, edit it and set an end date instead.",
            "Confirm delete", MessageBoxButton.YesNo);
        if (answer != MessageBoxResult.Yes) return;

        _rules.DeletePayment(row.Rule.GroupId);
        Changed = true;
        Reload();
        RulesGrid.Focus();
    }

    private void Add_Click(object sender, RoutedEventArgs e) => AddRule();
    private void Edit_Click(object sender, RoutedEventArgs e) => EditRule();
    private void Delete_Click(object sender, RoutedEventArgs e) => DeleteRule();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        var gridFocused = RulesGrid.IsKeyboardFocusWithin;

        if (e.Key == Key.Escape) Close();
        else if (e.Key == Key.F1) new ShortcutsWindow { Owner = this }.ShowDialog();
        else if ((ctrl && e.Key == Key.N) || (gridFocused && e.Key == Key.Insert)) AddRule();
        else if (e.Key == Key.F2 || (gridFocused && e.Key == Key.Enter)) EditRule();
        else if (gridFocused && e.Key == Key.Delete) DeleteRule();
        else if (ctrl && e.Key == Key.H) ShowHistoryCheck.IsChecked = ShowHistoryCheck.IsChecked != true;
        else if (ctrl && e.Key == Key.E) ShowEndedCheck.IsChecked = ShowEndedCheck.IsChecked != true;
        else return;

        e.Handled = true;
    }
}