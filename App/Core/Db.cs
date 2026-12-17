using Npgsql;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BookWarehouse;

public sealed class Db(string connectionString, NpgsqlTransaction? transaction = null)
{
    public static string Settings()
    {
        string? value = Environment.GetEnvironmentVariable("BW_CONNECTION");
        if (!string.IsNullOrWhiteSpace(value)) return value;
        string path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        using var file = JsonDocument.Parse(File.ReadAllText(path));
        return file.RootElement.GetProperty("ConnectionString").GetString()
            ?? throw new InvalidDataException("Проверьте ConnectionString в appsettings.json.");
    }

    public async Task<bool> CheckAsync()
    {
        try
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            using var cmd = new NpgsqlCommand("SELECT count(*) FROM roles", connection);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) >= 3;
        }
        catch (NpgsqlException error)
        {
            if (System.Diagnostics.Debugger.IsAttached && Environment.GetCommandLineArgs().Contains("--practice"))
                System.Diagnostics.Debugger.Break();
            System.Diagnostics.Debug.WriteLine(error.Message);
            return false;
        }
        catch (TimeoutException) { return false; }
    }

    // В приложении соединение арендуется из пула на время одной операции.
    // Интеграционные тесты используют одну транзакцию с откатом и точками сохранения.
    private async Task<T> RunAsync<T>(string sql, Func<NpgsqlCommand, Task<T>> action,
                                      (string key, object value)[] args)
    {
        await using var own = transaction == null ? new NpgsqlConnection(connectionString) : null;
        if (own != null) await own.OpenAsync();
        if (transaction != null) await transaction.SaveAsync("operation");
        using var command = new NpgsqlCommand(sql, own ?? transaction!.Connection, transaction);
        foreach (var arg in args) command.Parameters.AddWithValue(arg.key, arg.value);
        try
        {
            T result = await action(command);
            if (transaction != null) await transaction.ReleaseAsync("operation");
            return result;
        }
        catch
        {
            if (transaction != null) await transaction.RollbackAsync("operation");
            throw;
        }
    }

    internal Task<T[]> ReadAsync<T>(string sql, Func<NpgsqlDataReader, T> map,
                                     params (string, object)[] args) =>
        RunAsync(sql, async cmd =>
        {
            var rows = new List<T>();
            await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) rows.Add(map(reader));
            return rows.ToArray();
        }, args);

    internal Task<int> ExecuteAsync(string sql, params (string, object)[] args) =>
        RunAsync(sql, cmd => cmd.ExecuteNonQueryAsync(), args);

    internal Task<int> IdAsync(string sql, params (string, object)[] args) =>
        RunAsync(sql, async cmd => Convert.ToInt32(await cmd.ExecuteScalarAsync()), args);
}

public sealed class LoginService(Db db)
{
    public const int MaxAttempts = 3;
    public int Remaining { get; private set; } = MaxAttempts;
    internal static string Hash(string password) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password))).ToLowerInvariant();

    public async Task<AppUser?> AuthenticateAsync(string login, string password)
    {
        if (Remaining == 0) throw new InvalidOperationException("Попытки входа исчерпаны.");
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Введите логин и пароль.");
        const string sql = """
            SELECT u.user_id, u.full_name, r.role_name
            FROM users u JOIN roles r USING(role_id)
            WHERE u.login = @login AND u.password_hash = @hash AND u.is_active
            """;
        var found = await db.ReadAsync<AppUser>(sql, reader =>
        {
            int id = reader.GetInt32(0);
            string name = reader.GetString(1);
            return reader.GetString(2) switch
            {
                "Администратор" => new Administrator { Id = id, FullName = name },
                "Кладовщик" => new Storekeeper { Id = id, FullName = name },
                "Менеджер" => new Manager { Id = id, FullName = name },
                _ => throw new UnauthorizedAccessException("Роль пользователя не поддерживается.")
            };
        }, ("login", login.Trim()), ("hash", Hash(password)));
        await db.ExecuteAsync("INSERT INTO audit_log(login,success) VALUES(@name,@ok)",
                              ("name", login.Trim()), ("ok", found.Length > 0));
        if (found.Length == 0) Remaining--;
        return found.SingleOrDefault();
    }
}
