using System.Data;
using Genera.Importador.CsvImport;
using Genera.Importador.Database;
using Microsoft.Data.SqlClient;

namespace Genera.Importador;

public static class AttendanceImporter
{
    public static async Task<AttendanceDatabaseValidationResult> ImportAsync(
        CsvImportResult localResult,
        string connectionString,
        string rejectedRowsPath)
    {
        ArgumentNullException.ThrowIfNull(localResult);
        ArgumentException.ThrowIfNullOrWhiteSpace(rejectedRowsPath);

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();

        var validation = await AttendanceDatabaseValidator.ValidateOnConnectionAsync(localResult, connection);
        var rejectedRows = validation.LocalRejectedRows.Concat(validation.DatabaseRejectedRows);

        // El archivo de rechazos se escribe antes de iniciar la transacción de inserción.
        await RejectedRowsCsvWriter.WriteAsync(rejectedRowsPath, rejectedRows);

        if (!validation.DatabaseConfirmed || validation.EligibleRows.Count == 0)
        {
            return validation;
        }

        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        try
        {
            foreach (var eligibleMark in validation.EligibleRows)
            {
                await InsertMarkAsync(connection, transaction, eligibleMark);
            }

            await transaction.CommitAsync();
        }
        catch
        {
            try
            {
                await transaction.RollbackAsync();
            }
            catch
            {
                // Se conserva la excepción original; la capa CLI evita exponer datos de conexión.
            }

            throw;
        }

        return validation;
    }

    private static async Task InsertMarkAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        EligibleDatabaseMark eligibleMark)
    {
        var mark = eligibleMark.Mark;
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT dbo.Marcacion (TrabajadorId, FechaHora, Tipo, Origen)
            VALUES (@TrabajadorId, @FechaHora, @Tipo, @Origen);
            """;

        command.Parameters.Add("@TrabajadorId", SqlDbType.Int).Value = eligibleMark.TrabajadorId;

        var dateParameter = command.Parameters.Add("@FechaHora", SqlDbType.DateTime2);
        dateParameter.Scale = 0;
        dateParameter.Value = mark.FechaHora;

        command.Parameters.Add("@Tipo", SqlDbType.Char, 1).Value = mark.Tipo.ToString();

        var originParameter = command.Parameters.Add(
            "@Origen",
            SqlDbType.VarChar,
            Math.Max(mark.Origen.Length, 1));
        originParameter.Value = mark.Origen;

        await command.ExecuteNonQueryAsync();
    }
}
