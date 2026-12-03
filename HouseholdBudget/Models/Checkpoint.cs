namespace HouseholdBudget.Models;

public class Checkpoint
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public decimal Balance { get; set; }
}