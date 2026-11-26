using Microsoft.Data.SqlClient;

namespace Genera.Importador.Database;

public static class SqlServerDatabaseChecker
{
    public const string ExpectedDatabaseName = "PruebaGenera";

    public static bool IsExpectedDatabaseName(string? databaseName) =>
        string.Equals(databaseName, ExpectedDatabaseName, StringComparison.Ordinal);

    public static async Task<string?> ReadDatabaseNameAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();

        return await ReadDatabaseNameAsync(connection);
    }

    internal static async Task<string?> ReadDatabaseNameAsync(SqlConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT DB_NAME()";

        var result = await command.ExecuteScalarAsync();
        return result is string databaseName ? databaseName : null;
    }
}
