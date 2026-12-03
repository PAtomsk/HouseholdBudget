using HouseholdBudget.Models;

namespace HouseholdBudget.Data;

public class EntryRepository
{
    private readonly Database _database;

    public EntryRepository(Database database)
    {
        _database = database;
    }

    public int Add(Entry entry)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            INSERT INTO Entries (Date, Amount, CategoryId, Note)
            VALUES ($date, $amount, $categoryId, $note);
            SELECT last_insert_rowid();";
        command.Parameters.AddWithValue("$date", entry.Date.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$amount", Money.ToGrosze(entry.Amount));
        command.Parameters.AddWithValue("$categoryId", entry.CategoryId);
        command.Parameters.AddWithValue("$note", entry.Note);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public void Update(Entry entry)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            UPDATE Entries
            SET Date = $date, Amount = $amount, CategoryId = $categoryId, Note = $note
            WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", entry.Id);
        command.Parameters.AddWithValue("$date", entry.Date.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$amount", Money.ToGrosze(entry.Amount));
        command.Parameters.AddWithValue("$categoryId", entry.CategoryId);
        command.Parameters.AddWithValue("$note", entry.Note);
        command.ExecuteNonQuery();
    }

    public void Delete(int id)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Entries WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public List<Entry> GetBetween(DateTime from, DateTime to)
    {
        var result = new List<Entry>();

        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT e.Id, e.Date, e.Amount, e.CategoryId, c.Name, c.Kind, e.Note
            FROM Entries e
            JOIN Categories c ON c.Id = e.CategoryId
            WHERE e.Date >= $from AND e.Date <= $to
            ORDER BY e.Date DESC, e.Id DESC;";
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd"));

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new Entry
            {
                Id = reader.GetInt32(0),
                Date = DateTime.Parse(reader.GetString(1)),
                Amount = Money.ToZloty(reader.GetInt64(2)),
                CategoryId = reader.GetInt32(3),
                CategoryName = reader.GetString(4),
                Kind = reader.GetString(5),
                Note = reader.IsDBNull(6) ? "" : reader.GetString(6)
            });
        }
        return result;
    }
}