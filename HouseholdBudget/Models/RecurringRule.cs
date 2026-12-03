namespace HouseholdBudget.Models;

public class RecurringRule
{
    public int Id { get; set; }
    public int GroupId { get; set; }          // versions of the same payment share a GroupId
    public string Name { get; set; } = "";
    public decimal Amount { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public string ScheduleType { get; set; } = "Monthly";   // "Monthly" or "Days"
    public int Every { get; set; } = 1;
    public int DayOfMonth { get; set; } = 1;
    public DateTime AnchorDate { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public DateTime? LastGenerated { get; set; }

    public string ScheduleText
    {
        get
        {
            if (ScheduleType == "Days")
                return $"every {Every} days, from {AnchorDate:yyyy-MM-dd}";

            var text = (Every == 1 ? "every month" : $"every {Every} months") + $" on the {Ordinal(DayOfMonth)}";
            if (Every > 1) text += $" (cycle from {AnchorDate:yyyy-MM})";
            return text;
        }
    }

    private static string Ordinal(int n)
    {
        var suffix = (n % 100) is >= 11 and <= 13 ? "th" : (n % 10) switch
        {
            1 => "st",
            2 => "nd",
            3 => "rd",
            _ => "th"
        };
        return n + suffix;
    }
}