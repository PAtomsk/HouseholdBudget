using HouseholdBudget.Logic;
using HouseholdBudget.Models;
using Microsoft.Data.Sqlite;

namespace HouseholdBudget.Data;

public class RecurringRepository
{
    private readonly Database _database;

    public RecurringRepository(Database database)
    {
        _database = database;
    }

    private static string Day(DateTime date) => date.ToString("yyyy-MM-dd");

    private static object DateOrNull(DateTime? date) =>
        date.HasValue ? Day(date.Value) : DBNull.Value;

    private static void Run(SqliteConnection connection, SqliteTransaction? transaction,
                            string sql, params (string Name, object Value)[] args)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in args)
            command.Parameters.AddWithValue(name, value);
        command.ExecuteNonQuery();
    }

    // A rule with GroupId 0 starts a new payment: its GroupId becomes its own Id
    private static int Insert(SqliteConnection connection, SqliteTransaction? transaction, RecurringRule rule)
    {
        int id;
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = @"
                INSERT INTO RecurringRules
                    (Name, Amount, CategoryId, ScheduleType, Every, DayOfMonth, AnchorDate, ValidFrom, ValidTo, LastGenerated, GroupId)
                VALUES
                    ($name, $amount, $categoryId, $type, $every, $day, $anchor, $validFrom, $validTo, NULL, $group);
                SELECT last_insert_rowid();";
            command.Parameters.AddWithValue("$name", rule.Name);
            command.Parameters.AddWithValue("$amount", Money.ToGrosze(rule.Amount));
            command.Parameters.AddWithValue("$categoryId", rule.CategoryId);
            command.Parameters.AddWithValue("$type", rule.ScheduleType);
            command.Parameters.AddWithValue("$every", rule.Every);
            command.Parameters.AddWithValue("$day", rule.DayOfMonth);
            command.Parameters.AddWithValue("$anchor", Day(rule.AnchorDate));
            command.Parameters.AddWithValue("$validFrom", Day(rule.ValidFrom));
            command.Parameters.AddWithValue("$validTo", DateOrNull(rule.ValidTo));
            command.Parameters.AddWithValue("$group", rule.GroupId == 0 ? (object)DBNull.Value : rule.GroupId);
            id = Convert.ToInt32(command.ExecuteScalar());
        }

        if (rule.GroupId == 0)
            Run(connection, transaction, "UPDATE RecurringRules SET GroupId = Id WHERE Id = $id;", ("$id", id));
        return id;
    }

    // Adds a brand-new payment
    public int Add(RecurringRule rule)
    {
        using var connection = _database.OpenConnection();
        return Insert(connection, null, rule);
    }

    public List<RecurringRule> GetAll()
    {
        var result = new List<RecurringRule>();

        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT r.Id, r.Name, r.Amount, r.CategoryId, c.Name, r.ScheduleType, r.Every,
                   r.DayOfMonth, r.AnchorDate, r.ValidFrom, r.ValidTo, r.LastGenerated,
                   COALESCE(r.GroupId, r.Id)
            FROM RecurringRules r
            JOIN Categories c ON c.Id = r.CategoryId
            ORDER BY r.Name, r.ValidFrom;";

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new RecurringRule
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Amount = Money.ToZloty(reader.GetInt64(2)),
                CategoryId = reader.GetInt32(3),
                CategoryName = reader.GetString(4),
                ScheduleType = reader.GetString(5),
                Every = reader.GetInt32(6),
                DayOfMonth = reader.GetInt32(7),
                AnchorDate = DateTime.Parse(reader.GetString(8)),
                ValidFrom = DateTime.Parse(reader.GetString(9)),
                ValidTo = ReadDate(reader, 10),
                LastGenerated = ReadDate(reader, 11),
                GroupId = reader.GetInt32(12)
            });
        }
        return result;
    }

    private static DateTime? ReadDate(SqliteDataReader reader, int index)
    {
        if (reader.IsDBNull(index)) return null;
        return DateTime.Parse(reader.GetString(index));
    }

    // Entries created by one version
    public int CountEntries(int ruleId)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Entries WHERE RuleId = $id;";
        command.Parameters.AddWithValue("$id", ruleId);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    // Entries created by any version of a payment, dated 'from' or later
    public int CountPaymentEntries(int groupId, DateTime from)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT COUNT(*) FROM Entries
            WHERE Date >= $from
              AND RuleId IN (SELECT Id FROM RecurringRules WHERE GroupId = $group);";
        command.Parameters.AddWithValue("$from", Day(from));
        command.Parameters.AddWithValue("$group", groupId);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    // "Change from a date": the new values apply from 'effective' onward, across the whole payment.
    // The version containing the date is cut the day before; later versions are replaced.
    public void ChangeFrom(int groupId, RecurringRule replacement, DateTime effective)
    {
        var versions = GetAll().Where(v => v.GroupId == groupId).ToList();

        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();

        var cut = Day(effective.AddDays(-1));
        foreach (var v in versions)
        {
            if (v.ValidFrom.Date >= effective.Date)
            {
                // starts on or after the date: replaced entirely
                Run(connection, transaction, "DELETE FROM Entries WHERE RuleId = $id;", ("$id", v.Id));
                Run(connection, transaction, "DELETE FROM RecurringRules WHERE Id = $id;", ("$id", v.Id));
            }
            else if (v.ValidTo == null || v.ValidTo.Value.Date >= effective.Date)
            {
                // contains the date: cut the day before
                Run(connection, transaction, "UPDATE RecurringRules SET ValidTo = $cut WHERE Id = $id;",
                    ("$cut", cut), ("$id", v.Id));
                Run(connection, transaction,
                    "UPDATE RecurringRules SET LastGenerated = $cut WHERE Id = $id AND LastGenerated > $cut;",
                    ("$cut", cut), ("$id", v.Id));
                Run(connection, transaction, "DELETE FROM Entries WHERE RuleId = $id AND Date >= $from;",
                    ("$id", v.Id), ("$from", Day(effective)));
            }
        }

        replacement.GroupId = groupId;
        replacement.ValidFrom = effective;
        Insert(connection, transaction, replacement);
        transaction.Commit();
    }

    // "Fix a mistake": change one version in place. edited.ValidTo is the end of the whole payment.
    public void FixVersion(RecurringRule edited, bool applyToEntries)
    {
        var versions = GetAll().Where(v => v.GroupId == edited.GroupId).OrderBy(v => v.ValidFrom).ToList();
        var index = versions.FindIndex(v => v.Id == edited.Id);
        var old = versions[index];
        var previous = index > 0 ? versions[index - 1] : null;
        var last = versions[^1];
        var isLast = index == versions.Count - 1;

        var scheduleChanged = edited.ScheduleType != old.ScheduleType || edited.Every != old.Every
            || edited.DayOfMonth != old.DayOfMonth || edited.AnchorDate.Date != old.AnchorDate.Date;
        var startChanged = edited.ValidFrom.Date != old.ValidFrom.Date;

        // Moving the start date always recreates entries around the boundary, otherwise they'd be duplicated or missing
        var regenerate = startChanged || (applyToEntries && scheduleChanged);
        var updateFields = applyToEntries && !regenerate;

        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();

        // The version itself. Only the last version carries the payment's end date.
        Run(connection, transaction, @"
            UPDATE RecurringRules
            SET Name = $name, Amount = $amount, CategoryId = $categoryId, ScheduleType = $type,
                Every = $every, DayOfMonth = $day, AnchorDate = $anchor, ValidFrom = $from, ValidTo = $to
            WHERE Id = $id;",
            ("$name", edited.Name), ("$amount", Money.ToGrosze(edited.Amount)), ("$categoryId", edited.CategoryId),
            ("$type", edited.ScheduleType), ("$every", edited.Every), ("$day", edited.DayOfMonth),
            ("$anchor", Day(edited.AnchorDate)), ("$from", Day(edited.ValidFrom)),
            ("$to", isLast ? DateOrNull(edited.ValidTo) : DateOrNull(old.ValidTo)), ("$id", edited.Id));

        // The payment's end date, when this isn't the last version
        if (!isLast)
            Run(connection, transaction, "UPDATE RecurringRules SET ValidTo = $to WHERE Id = $id;",
                ("$to", DateOrNull(edited.ValidTo)), ("$id", last.Id));

        // A shortened end must not leave 'already generated' marked beyond it
        if (edited.ValidTo.HasValue)
            Run(connection, transaction,
                "UPDATE RecurringRules SET LastGenerated = $end WHERE Id = $id AND LastGenerated > $end;",
                ("$end", Day(edited.ValidTo.Value)), ("$id", last.Id));

        // The previous version ends the day before this one starts
        if (startChanged && previous != null)
        {
            var previousEnd = Day(edited.ValidFrom.AddDays(-1));
            Run(connection, transaction, "UPDATE RecurringRules SET ValidTo = $to WHERE Id = $id;",
                ("$to", previousEnd), ("$id", previous.Id));
            Run(connection, transaction,
                "UPDATE RecurringRules SET LastGenerated = $to WHERE Id = $id AND LastGenerated > $to;",
                ("$to", previousEnd), ("$id", previous.Id));
        }

        if (regenerate)
        {
            Run(connection, transaction, "DELETE FROM Entries WHERE RuleId = $id;", ("$id", edited.Id));
            Run(connection, transaction, "UPDATE RecurringRules SET LastGenerated = NULL WHERE Id = $id;",
                ("$id", edited.Id));

            if (startChanged && previous != null)
            {
                var boundary = old.ValidFrom < edited.ValidFrom ? old.ValidFrom : edited.ValidFrom;
                var before = Day(boundary.AddDays(-1));
                Run(connection, transaction, "DELETE FROM Entries WHERE RuleId = $id AND Date >= $from;",
                    ("$id", previous.Id), ("$from", Day(boundary)));
                Run(connection, transaction,
                    "UPDATE RecurringRules SET LastGenerated = $before WHERE Id = $id AND LastGenerated > $before;",
                    ("$before", before), ("$id", previous.Id));
            }
        }
        else if (updateFields)
        {
            Run(connection, transaction,
                "UPDATE Entries SET Amount = $amount, CategoryId = $categoryId, Note = $name WHERE RuleId = $id;",
                ("$amount", Money.ToGrosze(edited.Amount)), ("$categoryId", edited.CategoryId),
                ("$name", edited.Name), ("$id", edited.Id));
        }

        transaction.Commit();
    }

    // Deletes a whole payment (all versions). Entries it created stay, just no longer linked.
    public void DeletePayment(int groupId)
    {
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        Run(connection, transaction,
            "UPDATE Entries SET RuleId = NULL WHERE RuleId IN (SELECT Id FROM RecurringRules WHERE GroupId = $g);",
            ("$g", groupId));
        Run(connection, transaction, "DELETE FROM RecurringRules WHERE GroupId = $g;", ("$g", groupId));
        transaction.Commit();
    }

    // Creates entries for every payment that came due up to 'today'. Returns how many were created.
    public int GenerateDue(DateTime today)
    {
        var rules = GetAll();
        var created = 0;

        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();

        foreach (var rule in rules)
        {
            // An ended rule is generated only up to its end date
            var upTo = rule.ValidTo is DateTime end && end.Date < today.Date ? end : today;
            var start = rule.LastGenerated?.AddDays(1) ?? rule.ValidFrom;
            if (start.Date > upTo.Date) continue;

            foreach (var date in Schedule.Occurrences(rule, start, upTo))
            {
                Run(connection, transaction, @"
                    INSERT INTO Entries (Date, Amount, CategoryId, Note, RuleId)
                    VALUES ($date, $amount, $categoryId, $note, $ruleId);",
                    ("$date", Day(date)), ("$amount", Money.ToGrosze(rule.Amount)),
                    ("$categoryId", rule.CategoryId), ("$note", rule.Name), ("$ruleId", rule.Id));
                created++;
            }

            Run(connection, transaction, "UPDATE RecurringRules SET LastGenerated = $upTo WHERE Id = $id;",
                ("$upTo", Day(upTo)), ("$id", rule.Id));
        }

        transaction.Commit();
        return created;
    }
}