using HouseholdBudget.Models;
using Microsoft.Data.Sqlite;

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

    public bool Add(string name, string kind)
    {
        try
        {
            using var connection = _database.OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO Categories (Name, Kind, IsLocked) VALUES ($name, $kind, 0);";
            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$kind", kind);
            command.ExecuteNonQuery();
            return true;
        }
        catch (SqliteException)
        {
            return false;   // name already taken
        }
    }

    public bool Rename(int id, string newName)
    {
        try
        {
            using var connection = _database.OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE Categories SET Name = $name WHERE Id = $id AND IsLocked = 0;";
            command.Parameters.AddWithValue("$name", newName);
            command.Parameters.AddWithValue("$id", id);
            command.ExecuteNonQuery();
            return true;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    public bool Delete(int id)
    {
        try
        {
            using var connection = _database.OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Categories WHERE Id = $id AND IsLocked = 0;";
            command.Parameters.AddWithValue("$id", id);
            command.ExecuteNonQuery();
            return true;
        }
        catch (SqliteException)
        {
            return false;   // category is still used by entries
        }
    }
}