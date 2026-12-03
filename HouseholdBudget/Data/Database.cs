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
            );

            CREATE TABLE IF NOT EXISTS RecurringRules (
                Id            INTEGER PRIMARY KEY AUTOINCREMENT,
                Name          TEXT NOT NULL,
                Amount        INTEGER NOT NULL,
                CategoryId    INTEGER NOT NULL REFERENCES Categories(Id),
                ScheduleType  TEXT NOT NULL,
                Every         INTEGER NOT NULL,
                DayOfMonth    INTEGER NOT NULL,
                AnchorDate    TEXT NOT NULL,
                ValidFrom     TEXT NOT NULL,
                ValidTo       TEXT,
                LastGenerated TEXT,
                GroupId       INTEGER
            );";
        command.ExecuteNonQuery();

        EnsureEntryRuleColumn(connection);
        EnsureGroupColumn(connection);
        SeedCoreCategories(connection);

    }

    // Databases created in stage 1 have no RuleId column yet, so add it once
    private static void EnsureEntryRuleColumn(SqliteConnection connection)
    {
        using var check = connection.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Entries') WHERE name = 'RuleId';";
        if (Convert.ToInt32(check.ExecuteScalar()) > 0) return;

        using var alter = connection.CreateCommand();
        alter.CommandText = "ALTER TABLE Entries ADD COLUMN RuleId INTEGER REFERENCES RecurringRules(Id);";
        alter.ExecuteNonQuery();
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

    // Profiles created earlier have no GroupId column. Add it, and link versions that
    // were created by "change from a date" (same name, new one starts the day after the old one ended)
    private static void EnsureGroupColumn(SqliteConnection connection)
    {
        using var check = connection.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM pragma_table_info('RecurringRules') WHERE name = 'GroupId';";
        if (Convert.ToInt32(check.ExecuteScalar()) > 0) return;

        using var alter = connection.CreateCommand();
        alter.CommandText = @"
            ALTER TABLE RecurringRules ADD COLUMN GroupId INTEGER;
            UPDATE RecurringRules SET GroupId = Id;";
        alter.ExecuteNonQuery();

        int changed;
        var guard = 0;
        do
        {
            using var link = connection.CreateCommand();
            link.CommandText = @"
                UPDATE RecurringRules
                SET GroupId = (SELECT o.GroupId FROM RecurringRules o
                               WHERE o.Name = RecurringRules.Name AND o.ValidTo IS NOT NULL
                                 AND date(o.ValidTo, '+1 day') = RecurringRules.ValidFrom
                                 AND o.GroupId <> RecurringRules.GroupId LIMIT 1)
                WHERE EXISTS (SELECT 1 FROM RecurringRules o
                              WHERE o.Name = RecurringRules.Name AND o.ValidTo IS NOT NULL
                                AND date(o.ValidTo, '+1 day') = RecurringRules.ValidFrom
                                AND o.GroupId <> RecurringRules.GroupId);";
            changed = link.ExecuteNonQuery();
        } while (changed > 0 && ++guard < 20);
    }
}