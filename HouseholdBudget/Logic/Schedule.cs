using HouseholdBudget.Models;

namespace HouseholdBudget.Logic;

public static class Schedule
{
    // All dates between from and to (inclusive) on which the rule is due
    public static List<DateTime> Occurrences(RecurringRule rule, DateTime from, DateTime to)
    {
        var result = new List<DateTime>();
        var every = Math.Max(1, rule.Every);

        if (rule.ValidFrom.Date > from.Date) from = rule.ValidFrom;
        if (rule.ValidTo is DateTime end && end.Date < to.Date) to = end;
        from = from.Date;
        to = to.Date;
        if (from > to) return result;

        var anchor = rule.AnchorDate.Date;

        if (rule.ScheduleType == "Days")
        {
            var date = anchor;
            if (from > anchor)
            {
                var steps = (int)Math.Ceiling((from - anchor).TotalDays / every);
                date = anchor.AddDays(steps * every);
            }
            for (; date <= to; date = date.AddDays(every))
                result.Add(date);
        }
        else
        {
            var anchorMonth = new DateTime(anchor.Year, anchor.Month, 1);
            var month = new DateTime(from.Year, from.Month, 1);

            for (; month <= to; month = month.AddMonths(1))
            {
                var monthsSinceAnchor = (month.Year - anchorMonth.Year) * 12 + month.Month - anchorMonth.Month;
                if (monthsSinceAnchor < 0 || monthsSinceAnchor % every != 0) continue;

                var day = Math.Min(rule.DayOfMonth, DateTime.DaysInMonth(month.Year, month.Month));
                var date = new DateTime(month.Year, month.Month, day);
                if (date >= from && date <= to) result.Add(date);
            }
        }
        return result;
    }
}