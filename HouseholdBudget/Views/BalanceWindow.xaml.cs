using System.Globalization;
using System.Windows;
using HouseholdBudget.Models;

namespace HouseholdBudget.Views;

public partial class BalanceWindow : Window
{
    public Checkpoint Result { get; private set; } = new();

    public BalanceWindow()
    {
        InitializeComponent();
        DatePick.SelectedDate = DateTime.Today;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (DatePick.SelectedDate is not DateTime date)
        {
            MessageBox.Show("Pick a date.");
            return;
        }

        var text = BalanceBox.Text.Trim().Replace(" ", "").Replace(',', '.');
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var balance))
        {
            MessageBox.Show("Enter the balance, for example 4200.75");
            return;
        }

        Result = new Checkpoint { Date = date, Balance = balance };
        DialogResult = true;
    }
}