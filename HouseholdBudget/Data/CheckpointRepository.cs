using HouseholdBudget.Models;

namespace HouseholdBudget.Data;

public class CheckpointRepository
{
    private readonly Database _database;

    public CheckpointRepository(Database database)
    {
        _database = database;
    }

    public void Add(Checkpoint checkpoint)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Checkpoints (Date, Balance) VALUES ($date, $balance);";
        command.Parameters.AddWithValue("$date", checkpoint.Date.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$balance", Money.ToGrosze(checkpoint.Balance));
        command.ExecuteNonQuery();
    }

    public List<Checkpoint> GetAll()
    {
        var result = new List<Checkpoint>();

        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Date, Balance FROM Checkpoints ORDER BY Date, Id;";

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new Checkpoint
            {
                Id = reader.GetInt32(0),
                Date = DateTime.Parse(reader.GetString(1)),
                Balance = Money.ToZloty(reader.GetInt64(2))
            });
        }
        return result;
    }



    public Checkpoint? GetLatest()
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Date, Balance FROM Checkpoints ORDER BY Date DESC, Id DESC LIMIT 1;";

        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;

        return new Checkpoint
        {
            Id = reader.GetInt32(0),
            Date = DateTime.Parse(reader.GetString(1)),
            Balance = Money.ToZloty(reader.GetInt64(2))
        };
    }




}