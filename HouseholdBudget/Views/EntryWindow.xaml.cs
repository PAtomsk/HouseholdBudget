using System.Globalization;
using System.Windows;
using HouseholdBudget.Models;

namespace HouseholdBudget.Views;

public partial class EntryWindow : Window
{
    private readonly Entry? _existing;

    public Entry Result { get; private set; } = new();

    public EntryWindow(List<Category> categories, Entry? existing)
    {
        InitializeComponent();
        _existing = existing;
        CategoryBox.ItemsSource = categories;

        if (existing == null)
        {
            Title = "Add entry";
            DatePick.SelectedDate = DateTime.Today;
            CategoryBox.SelectedIndex = 0;
        }
        else
        {
            Title = "Edit entry";
            DatePick.SelectedDate = existing.Date;
            CategoryBox.SelectedItem = categories.FirstOrDefault(c => c.Id == existing.CategoryId);
            AmountBox.Text = existing.Amount.ToString("0.00");
            NoteBox.Text = existing.Note;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (DatePick.SelectedDate is not DateTime date)
        {
            MessageBox.Show("Pick a date.");
            return;
        }
        if (CategoryBox.SelectedItem is not Category category)
        {
            MessageBox.Show("Pick a category.");
            return;
        }

        // Accept both 125,50 and 125.50
        var text = AmountBox.Text.Trim().Replace(" ", "").Replace(',', '.');
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            MessageBox.Show("Enter a positive amount, for example 125.50");
            return;
        }

        Result = new Entry
        {
            Id = _existing?.Id ?? 0,
            Date = date,
            Amount = amount,
            CategoryId = category.Id,
            Note = NoteBox.Text.Trim()
        };
        DialogResult = true;   // closes the dialog and reports "saved"
    }
}