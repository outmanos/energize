using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Energize.Models;

namespace Energize.Data;

public sealed class AppDatabase
{
    private readonly string _connectionString;
    public string DatabasePath { get; }

    public AppDatabase(string? databasePath = null)
    {
        DatabasePath = databasePath ?? ResolveDefaultDatabasePath();
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    private static string ResolveDefaultDatabasePath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dataDirectory = Path.Combine(localAppData, "Energize");
        var databasePath = Path.Combine(dataDirectory, "energize.db");
        var migrationMarkerPath = Path.Combine(dataDirectory, "legacy-migration-complete");

        if (File.Exists(databasePath))
        {
            MarkLegacyMigrationComplete(migrationMarkerPath);
            return databasePath;
        }

        // The pre-release Energize Lite database is copied only once. Without
        // the marker, deleting the current database would pull the old copy back.
        if (File.Exists(migrationMarkerPath))
            return databasePath;

        var legacyDataDirectory = Path.Combine(localAppData, "EnergizeLite");
        var legacyDatabasePath = Path.Combine(legacyDataDirectory, "energize-lite.db");
        if (!File.Exists(legacyDatabasePath))
            return databasePath;

        Directory.CreateDirectory(dataDirectory);
        File.Copy(legacyDatabasePath, databasePath);
        foreach (var suffix in new[] { "-wal", "-shm" })
        {
            var legacySidecar = legacyDatabasePath + suffix;
            if (File.Exists(legacySidecar))
                File.Copy(legacySidecar, databasePath + suffix);
        }

        MarkLegacyMigrationComplete(migrationMarkerPath);
        return databasePath;
    }

    private static void MarkLegacyMigrationComplete(string markerPath)
    {
        if (!File.Exists(markerPath))
            File.WriteAllText(markerPath, "Migration complete.");
    }
    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    public void Initialize()
    {
        using var connection = OpenConnection();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS customfoods (
                    id TEXT PRIMARY KEY,
                    title TEXT NOT NULL,
                    data TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS trackedfoods (
                    id TEXT PRIMARY KEY,
                    title TEXT NOT NULL,
                    date_eaten INTEGER NOT NULL,
                    date_added INTEGER NOT NULL,
                    data TEXT NOT NULL
                );
                CREATE INDEX IF NOT EXISTS ix_trackedfoods_date_eaten ON trackedfoods(date_eaten);
                CREATE TABLE IF NOT EXISTS app_state (
                    id INTEGER PRIMARY KEY CHECK (id = 1),
                    app_settings TEXT NULL,
                    body_targets TEXT NULL,
                    completed_days TEXT NULL,
                    completed_intro_version INTEGER NULL,
                    backup_extra TEXT NULL
                );
                INSERT OR IGNORE INTO app_state(id) VALUES (1);
                CREATE TABLE IF NOT EXISTS meta (
                    key TEXT PRIMARY KEY,
                    value TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS meals (
                    id TEXT PRIMARY KEY,
                    title TEXT NOT NULL,
                    data TEXT NOT NULL
                );
                """;
            command.ExecuteNonQuery();
        }

    }

    private static string? GetMeta(SqliteConnection connection, string key)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM meta WHERE key = $key";
        command.Parameters.AddWithValue("$key", key);
        return command.ExecuteScalar() as string;
    }

    private static void SetMeta(SqliteConnection connection, string key, string value)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO meta(key,value) VALUES($key,$value) ON CONFLICT(key) DO UPDATE SET value=excluded.value";
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    public List<Food> GetCustomFoods()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT data FROM customfoods ORDER BY title COLLATE NOCASE";
        using var reader = command.ExecuteReader();
        var foods = new List<Food>();
        while (reader.Read())
        {
            try
            {
                var food = BackupJson.Deserialize<Food>(reader.GetString(0));
                if (food is not null) foods.Add(food);
            }
            catch { }
        }
        return foods;
    }

    public List<FoodTracked> GetTrackedFoods(DateTime localDate)
    {
        var start = BackupJson.LocalDateTimeToUnixMs(localDate.Date);
        var end = BackupJson.LocalDateTimeToUnixMs(localDate.Date.AddDays(1));
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT data FROM trackedfoods WHERE date_eaten >= $start AND date_eaten < $end ORDER BY date_eaten ASC, title COLLATE NOCASE";
        command.Parameters.AddWithValue("$start", start);
        command.Parameters.AddWithValue("$end", end);
        using var reader = command.ExecuteReader();
        var foods = new List<FoodTracked>();
        while (reader.Read())
        {
            try
            {
                var food = BackupJson.Deserialize<FoodTracked>(reader.GetString(0));
                if (food is not null) foods.Add(food);
            }
            catch { }
        }
        return foods;
    }

    public HashSet<DateTime> GetTrackedDates() =>
        GetAllTrackedFoods()
            .Select(food => BackupJson.UnixMsToLocal(food.DateEaten).Date)
            .ToHashSet();
    public List<FoodTracked> GetAllTrackedFoods()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT data FROM trackedfoods ORDER BY date_eaten ASC";
        using var reader = command.ExecuteReader();
        var foods = new List<FoodTracked>();
        while (reader.Read())
        {
            try
            {
                var food = BackupJson.Deserialize<FoodTracked>(reader.GetString(0));
                if (food is not null) foods.Add(food);
            }
            catch { }
        }
        return foods;
    }

    public int GetCustomFoodCount()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM customfoods";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public int GetTrackedFoodCount()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM trackedfoods";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public (int DaysTracked, DateTime? FirstDay) GetTrackingSummary()
    {
        var foods = GetAllTrackedFoods();
        if (foods.Count == 0)
            return (0, null);

        var daysTracked = foods
            .Select(food => BackupJson.UnixMsToLocal(food.DateEaten).Date)
            .Distinct()
            .Count();
        var firstTimestamp = foods.Min(food => food.DateAdded > 0 ? food.DateAdded : food.DateEaten);
        return (daysTracked, BackupJson.UnixMsToLocal(firstTimestamp).Date);
    }
    public void UpsertCustomFood(Food food)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        UpsertCustomFood(connection, transaction, food);
        transaction.Commit();
    }

    private static void UpsertCustomFood(SqliteConnection connection, SqliteTransaction transaction, Food food)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO customfoods(id,title,data) VALUES($id,$title,$data)
            ON CONFLICT(id) DO UPDATE SET title=excluded.title, data=excluded.data
            """;
        command.Parameters.AddWithValue("$id", food.Id);
        command.Parameters.AddWithValue("$title", food.Title);
        command.Parameters.AddWithValue("$data", BackupJson.Serialize(food, indented: false));
        command.ExecuteNonQuery();
    }

    public void DeleteCustomFood(string id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM customfoods WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }


    public List<MealTemplate> GetMeals()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT data FROM meals ORDER BY title COLLATE NOCASE";
        using var reader = command.ExecuteReader();
        var meals = new List<MealTemplate>();
        while (reader.Read())
        {
            try
            {
                var meal = BackupJson.Deserialize<MealTemplate>(reader.GetString(0));
                if (meal is not null)
                    meals.Add(meal);
            }
            catch { }
        }
        return meals;
    }

    public void UpsertMeal(MealTemplate meal)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        UpsertMeal(connection, transaction, meal);
        transaction.Commit();
    }

    private static void UpsertMeal(SqliteConnection connection, SqliteTransaction transaction, MealTemplate meal)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO meals(id,title,data) VALUES($id,$title,$data)
            ON CONFLICT(id) DO UPDATE SET title=excluded.title, data=excluded.data
            """;
        command.Parameters.AddWithValue("$id", meal.Id);
        command.Parameters.AddWithValue("$title", meal.Title);
        command.Parameters.AddWithValue("$data", BackupJson.Serialize(meal, indented: false));
        command.ExecuteNonQuery();
    }

    public void DeleteMeal(string id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM meals WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }
    public void UpsertTrackedFood(FoodTracked food)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        UpsertTrackedFood(connection, transaction, food);
        transaction.Commit();
    }

    private static void UpsertTrackedFood(SqliteConnection connection, SqliteTransaction transaction, FoodTracked food)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO trackedfoods(id,title,date_eaten,date_added,data) VALUES($id,$title,$dateEaten,$dateAdded,$data)
            ON CONFLICT(id) DO UPDATE SET title=excluded.title, date_eaten=excluded.date_eaten,
                date_added=excluded.date_added, data=excluded.data
            """;
        command.Parameters.AddWithValue("$id", food.Id);
        command.Parameters.AddWithValue("$title", food.Title);
        command.Parameters.AddWithValue("$dateEaten", food.DateEaten);
        command.Parameters.AddWithValue("$dateAdded", food.DateAdded);
        command.Parameters.AddWithValue("$data", BackupJson.Serialize(food, indented: false));
        command.ExecuteNonQuery();
    }

    public void DeleteTrackedFood(string id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM trackedfoods WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void ClearAllData()
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM trackedfoods; DELETE FROM customfoods; DELETE FROM meals; DELETE FROM app_state; INSERT INTO app_state(id) VALUES(1);";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public JsonNode? GetAppSettings()
    {
        return GetStateField("app_settings");
    }


    public void SetAppSettings(JsonNode? settings)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE app_state SET app_settings=$settings WHERE id=1";
        command.Parameters.AddWithValue("$settings", settings?.ToJsonString() ?? (object)DBNull.Value);
        command.ExecuteNonQuery();
    }
    public JsonNode? GetBodyTargets()
    {
        return GetStateField("body_targets");
    }


    public void SetBodyTargets(JsonNode? bodyTargets)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE app_state SET body_targets=$bodyTargets WHERE id=1";
        command.Parameters.AddWithValue("$bodyTargets", bodyTargets?.ToJsonString() ?? (object)DBNull.Value);
        command.ExecuteNonQuery();
    }
    public JsonNode? GetCompletedDays()
    {
        return GetStateField("completed_days");
    }

    public int? GetCompletedIntroductionVersion()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT completed_intro_version FROM app_state WHERE id=1";
        var value = command.ExecuteScalar();
        return value is null or DBNull ? null : Convert.ToInt32(value);
    }


    public void SetCompletedIntroductionVersion(int? version)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE app_state SET completed_intro_version=$version WHERE id=1";
        command.Parameters.AddWithValue("$version", version.HasValue ? version.Value : DBNull.Value);
        command.ExecuteNonQuery();
    }
    private JsonNode? GetStateField(string column)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {column} FROM app_state WHERE id=1";
        var value = command.ExecuteScalar();
        if (value is null or DBNull) return null;
        try { return JsonNode.Parse((string)value); }
        catch { return null; }
    }


    public string? GetPreference(string key)
    {
        using var connection = OpenConnection();
        return GetMeta(connection, "pref:" + key);
    }

    public void SetPreference(string key, string value)
    {
        using var connection = OpenConnection();
        SetMeta(connection, "pref:" + key, value);
    }
    public BackupData CreateBackup()
    {
        var backup = new BackupData
        {
            CustomFood = GetCustomFoods(),
            TrackedFood = GetAllTrackedFoods(),
            CompletedDays = GetCompletedDays(),
            AppSettings = GetAppSettings(),
            BodyTargets = GetBodyTargets(),
            CompletedIntroductionVersion = GetCompletedIntroductionVersion(),
            EnergizeMeals = GetMeals()
        };

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT backup_extra FROM app_state WHERE id=1";
        var extraJson = command.ExecuteScalar() as string;
        if (!string.IsNullOrWhiteSpace(extraJson))
        {
            try { backup.AdditionalData = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(extraJson); }
            catch { }
        }
        return backup;
    }

    public ImportResult ImportBackup(BackupData backup, bool replace)
    {
        if (backup.CustomFood is null && backup.TrackedFood is null)
            throw new InvalidOperationException("The backup contains neither custom foods nor tracked foods.");

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        if (replace)
        {
            using var clear = connection.CreateCommand();
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM trackedfoods; DELETE FROM customfoods; DELETE FROM meals; DELETE FROM app_state; INSERT INTO app_state(id) VALUES(1);";
            clear.ExecuteNonQuery();
        }

        var customCount = 0;
        var trackedCount = 0;
        if (backup.CustomFood is not null)
        {
            foreach (var food in backup.CustomFood)
            {
                UpsertCustomFood(connection, transaction, food);
                customCount++;
            }
        }

        if (backup.TrackedFood is not null)
        {
            foreach (var food in backup.TrackedFood)
            {
                UpsertTrackedFood(connection, transaction, food);
                trackedCount++;
            }
        }

        if (backup.EnergizeMeals is not null)
        {
            foreach (var meal in backup.EnergizeMeals)
                UpsertMeal(connection, transaction, meal);
        }

        SaveImportedState(connection, transaction, backup, replace);
        transaction.Commit();

        return new ImportResult(customCount, trackedCount);
    }

    private static void SaveImportedState(SqliteConnection connection, SqliteTransaction transaction, BackupData backup, bool replace)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;

        if (replace)
        {
            command.CommandText = """
                UPDATE app_state SET
                    app_settings=$settings,
                    body_targets=$bodyTargets,
                    completed_days=$completedDays,
                    completed_intro_version=$intro,
                    backup_extra=$extra
                WHERE id=1
                """;
        }
        else
        {
            command.CommandText = """
                UPDATE app_state SET
                    app_settings=COALESCE($settings, app_settings),
                    body_targets=COALESCE($bodyTargets, body_targets),
                    completed_days=COALESCE($completedDays, completed_days),
                    completed_intro_version=COALESCE($intro, completed_intro_version),
                    backup_extra=COALESCE($extra, backup_extra)
                WHERE id=1
                """;
        }

        command.Parameters.AddWithValue("$settings", backup.AppSettings?.ToJsonString() ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$bodyTargets", backup.BodyTargets?.ToJsonString() ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$completedDays", backup.CompletedDays?.ToJsonString() ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$intro", backup.CompletedIntroductionVersion ?? (object)DBNull.Value);

        string? extra = null;
        if (backup.AdditionalData is not null && backup.AdditionalData.Count > 0)
            extra = JsonSerializer.Serialize(backup.AdditionalData);

        command.Parameters.AddWithValue("$extra", extra ?? (object)DBNull.Value);
        command.ExecuteNonQuery();
    }
}

public sealed record ImportResult(int CustomFoodCount, int TrackedFoodCount);

