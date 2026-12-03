using Microsoft.Data.Sqlite;

namespace HouseholdBudget.Data;

public class Database
{
    private readonly string _connectionString;

    public Database(string filePath)
    {
        _connectionString = $"Data Source={filePath}";
    }

    public SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();

        // SQLite ignores links between tables unless asked to enforce them
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = ON;";
        command.ExecuteNonQuery();

        return connection;
    }

    public void Initialize()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = @"
            CREATE TABLE IF NOT EXISTS Categories (
                Id       INTEGER PRIMARY KEY AUTOINCREMENT,
                Name     TEXT NOT NULL UNIQUE,
                Kind     TEXT NOT NULL,
                IsLocked INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS Entries (
                Id         INTEGER PRIMARY KEY AUTOINCREMENT,
                Date       TEXT NOT NULL,
                Amount     INTEGER NOT NULL,
                CategoryId INTEGER NOT NULL REFERENCES Categories(Id),
                Note       TEXT
            );

            CREATE TABLE IF NOT EXISTS Checkpoints (
                Id      INTEGER PRIMARY KEY AUTOINCREMENT,
                Date    TEXT NOT NULL,
                Balance INTEGER NOT NULL
            );";
        command.ExecuteNonQuery();

        SeedCoreCategories(connection);
    }

    private static void SeedCoreCategories(SqliteConnection connection)
    {
        var core = new (string Name, string Kind)[]
        {
            ("Fixed", "Expense"),
            ("Food", "Expense"),
            ("Mortgage overpayment", "Expense"),
            ("Cash", "Expense"),
            ("Salary", "Income"),
            ("Other income", "Income"),
        };

        foreach (var (name, kind) in core)
        {
            using var command = connection.CreateCommand();
            command.CommandText = @"
                INSERT OR IGNORE INTO Categories (Name, Kind, IsLocked)
                VALUES ($name, $kind, 1);";
            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$kind", kind);
            command.ExecuteNonQuery();
        }
    }
}