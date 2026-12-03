using HouseholdBudget.Models;

namespace HouseholdBudget.Data;

public class CategoryRepository
{
    private readonly Database _database;

    public CategoryRepository(Database database)
    {
        _database = database;
    }

    public List<Category> GetAll()
    {
        var result = new List<Category>();

        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, Kind, IsLocked FROM Categories ORDER BY Kind, Name;";

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new Category
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Kind = reader.GetString(2),
                IsLocked = reader.GetInt32(3) == 1
            });
        }
        return result;
    }
}