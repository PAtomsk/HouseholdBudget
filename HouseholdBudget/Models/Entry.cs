namespace HouseholdBudget.Models;

public class Entry
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public decimal Amount { get; set; }      // always positive; the category's Kind says income or expense
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public string Kind { get; set; } = "Expense";
    public string Note { get; set; } = "";
}