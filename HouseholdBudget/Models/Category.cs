namespace HouseholdBudget.Models;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "Expense";   // "Expense" or "Income"
    public bool IsLocked { get; set; }               // core categories can't be removed
}