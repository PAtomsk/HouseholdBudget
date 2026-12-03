using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using HouseholdBudget.Models;

namespace HouseholdBudget.Views;

public partial class RuleWindow : Window
{
    private readonly RecurringRule? _existing;
    private readonly List<RecurringRule> _versions;

    public RecurringRule Result { get; private set; } = new();
    public bool ChangeFromDate { get; private set; }
    public DateTime EffectiveDate { get; private set; }

    // 'existing' is the version being edited, 'versions' are all versions of that payment
    public RuleWindow(List<Category> categories, RecurringRule? existing, List<RecurringRule>? versions = null)
    {
        InitializeComponent();
        _existing = existing;
        _versions = (versions ?? new List<RecurringRule>()).OrderBy(v => v.ValidFrom).ToList();
        CategoryBox.ItemsSource = categories;

        if (existing == null)
        {
            Title = "Add recurring payment";
            EditPanel.Visibility = Visibility.Collapsed;
            CategoryBox.SelectedIndex = 0;
            TypeBox.SelectedIndex = 0;
            EveryBox.Text = "1";
            DayBox.Text = "1";
            AnchorPick.SelectedDate = DateTime.Today;
        }
        else
        {
            Title = "Edit recurring payment";
            NameBox.Text = existing.Name;
            AmountBox.Text = existing.Amount.ToString("0.00");
            CategoryBox.SelectedItem = categories.FirstOrDefault(c => c.Id == existing.CategoryId);
            TypeBox.SelectedIndex = existing.ScheduleType == "Days" ? 1 : 0;
            EveryBox.Text = existing.Every.ToString();
            DayBox.Text = existing.DayOfMonth.ToString();
            AnchorPick.SelectedDate = existing.AnchorDate;
            EffectivePick.SelectedDate = DateTime.Today;
            StartPick.SelectedDate = existing.ValidFrom;

            // The end date belongs to the whole payment, so it comes from the last version
            if (_versions.Count > 0 && _versions[^1].ValidTo is DateTime end)
            {
                EndsCheck.IsChecked = true;
                EndsPick.SelectedDate = end;
            }

            VersionInfo.Visibility = Visibility.Visible;
            VersionInfo.Text = $"Showing the version valid from {existing.ValidFrom:yyyy-MM-dd}"
                + (existing.ValidTo is DateTime t ? $" to {t:yyyy-MM-dd}" : "")
                + $". This payment has {_versions.Count} version(s).";
        }
    }

    private void Type_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (TypeBox.SelectedItem is not ComboBoxItem item) return;
        var monthly = (string)item.Tag == "Monthly";

        UnitText.Text = monthly ? " months" : " days";
        DayPanel.Visibility = monthly ? Visibility.Visible : Visibility.Collapsed;
        AnchorLabel.Text = monthly ? "Cycle starts" : "First payment date";
        AnchorHint.Text = monthly
            ? "Decides which months count when repeating every 2 or more months. For a new rule, nothing before this date is created."
            : "Payments repeat every N days counting from this date. For a new rule, nothing before this date is created.";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name == "")
        {
            MessageBox.Show("Type a name.");
            return;
        }

        var amountText = AmountBox.Text.Trim().Replace(" ", "").Replace(',', '.');
        if (!decimal.TryParse(amountText, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            MessageBox.Show("Enter a positive amount, for example 125.50");
            return;
        }

        if (CategoryBox.SelectedItem is not Category category)
        {
            MessageBox.Show("Pick a category.");
            return;
        }

        var monthly = (string)((ComboBoxItem)TypeBox.SelectedItem).Tag == "Monthly";

        if (!int.TryParse(EveryBox.Text.Trim(), out var every) || every < 1)
        {
            MessageBox.Show("'Repeat every' must be a whole number, 1 or more.");
            return;
        }

        var day = _existing?.DayOfMonth ?? 1;
        if (monthly && (!int.TryParse(DayBox.Text.Trim(), out day) || day < 1 || day > 31))
        {
            MessageBox.Show("Day of the month must be between 1 and 31.");
            return;
        }

        if (AnchorPick.SelectedDate is not DateTime anchor)
        {
            MessageBox.Show("Pick the first payment / cycle start date.");
            return;
        }

        var changeFrom = _existing != null && ChangeFromRadio.IsChecked == true;
        var index = _existing == null ? -1 : _versions.FindIndex(v => v.Id == _existing.Id);
        var isLast = index == _versions.Count - 1;
        var first = _versions.FirstOrDefault();
        var last = _versions.LastOrDefault();

        var effective = DateTime.MinValue;
        DateTime validFrom;

        if (_existing == null)
        {
            validFrom = anchor;
        }
        else if (changeFrom)
        {
            if (EffectivePick.SelectedDate is not DateTime picked)
            {
                MessageBox.Show("Pick the date the change takes effect.");
                return;
            }
            effective = picked;

            if (first != null && effective.Date < first.ValidFrom.Date)
            {
                MessageBox.Show($"This payment starts on {first.ValidFrom:yyyy-MM-dd}, so a change can't take effect earlier. " +
                                "To move the start, choose 'Fix a mistake'.");
                return;
            }
            if (last?.ValidTo is DateTime lastEnd && effective.Date > lastEnd.Date)
            {
                MessageBox.Show($"This payment ended on {lastEnd:yyyy-MM-dd}. Pick an earlier date, " +
                                "or use 'Fix a mistake' to remove the end date first.");
                return;
            }
            validFrom = effective;
        }
        else
        {
            if (StartPick.SelectedDate is not DateTime start)
            {
                MessageBox.Show("Pick the date this version starts.");
                return;
            }
            if (index > 0 && start.Date <= _versions[index - 1].ValidFrom.Date)
            {
                MessageBox.Show($"The start must be after the previous version's start ({_versions[index - 1].ValidFrom:yyyy-MM-dd}).");
                return;
            }
            if (index >= 0 && !isLast && start.Date >= _versions[index + 1].ValidFrom.Date)
            {
                MessageBox.Show($"The start must be before the next version's start ({_versions[index + 1].ValidFrom:yyyy-MM-dd}).");
                return;
            }
            validFrom = start;
        }

        DateTime? validTo = null;
        if (EndsCheck.IsChecked == true)
        {
            if (EndsPick.SelectedDate is not DateTime endDate)
            {
                MessageBox.Show("Pick the end date or untick 'Payment ends on'.");
                return;
            }

            var minEnd = (_existing == null || changeFrom || isLast) ? validFrom : last!.ValidFrom;
            if (endDate.Date < minEnd.Date)
            {
                MessageBox.Show($"The end date can't be before {minEnd:yyyy-MM-dd}.");
                return;
            }
            validTo = endDate;
        }

        Result = new RecurringRule
        {
            Id = changeFrom ? 0 : (_existing?.Id ?? 0),
            GroupId = _existing?.GroupId ?? 0,
            Name = name,
            Amount = amount,
            CategoryId = category.Id,
            ScheduleType = monthly ? "Monthly" : "Days",
            Every = every,
            DayOfMonth = day,
            AnchorDate = anchor,
            ValidFrom = validFrom,
            ValidTo = validTo
        };
        ChangeFromDate = changeFrom;
        EffectiveDate = effective;
        DialogResult = true;
    }
}