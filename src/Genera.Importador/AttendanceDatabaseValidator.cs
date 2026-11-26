using System.Data;
using Genera.Importador.CsvImport;
using Microsoft.Data.SqlClient;

namespace Genera.Importador.Database;

public sealed record DatabaseWorker(int TrabajadorId, int EmpresaId, bool Activo);

public enum AttendanceDatabaseDecision
{
    Eligible,
    WorkerNotFound,
    WorkerInactive,
    WorkerOutsideCompany,
    DuplicateMark
}

public static class AttendanceDatabaseClassifier
{
    public static AttendanceDatabaseDecision Classify(DatabaseWorker? worker, bool duplicateMarkExists)
    {
        if (worker is null)
        {
            return AttendanceDatabaseDecision.WorkerNotFound;
        }

        if (!worker.Activo)
        {
            return AttendanceDatabaseDecision.WorkerInactive;
        }

        if (worker.EmpresaId != 1)
        {
            return AttendanceDatabaseDecision.WorkerOutsideCompany;
        }

        return duplicateMarkExists
            ? AttendanceDatabaseDecision.DuplicateMark
            : AttendanceDatabaseDecision.Eligible;
    }

    public static string GetRejectionReason(AttendanceDatabaseDecision decision) => decision switch
    {
        AttendanceDatabaseDecision.WorkerNotFound => "No existe un trabajador con el RUT indicado.",
        AttendanceDatabaseDecision.WorkerInactive => "El trabajador está inactivo.",
        AttendanceDatabaseDecision.WorkerOutsideCompany => "El trabajador no pertenece a la empresa 1.",
        AttendanceDatabaseDecision.DuplicateMark => "La marcación ya existe en la base de datos.",
        _ => throw new ArgumentOutOfRangeException(nameof(decision), decision, "La fila no fue rechazada.")
    };
}

public sealed record AttendanceDatabaseValidationResult(
    bool DatabaseConfirmed,
    string? ActiveDatabaseName,
    int RowsRead,
    IReadOnlyList<EligibleDatabaseMark> EligibleRows,
    IReadOnlyList<RejectedCsvRow> LocalRejectedRows,
    IReadOnlyList<RejectedCsvRow> DatabaseRejectedRows);

public sealed record EligibleDatabaseMark(AttendanceMark Mark, int TrabajadorId);

public static class AttendanceDatabaseValidator
{
    public static async Task<AttendanceDatabaseValidationResult> ValidateAsync(
        CsvImportResult localResult,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(localResult);

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();

        return await ValidateOnConnectionAsync(localResult, connection);
    }

    internal static async Task<AttendanceDatabaseValidationResult> ValidateOnConnectionAsync(
        CsvImportResult localResult,
        SqlConnection connection)
    {
        ArgumentNullException.ThrowIfNull(localResult);
        ArgumentNullException.ThrowIfNull(connection);

        // Se verifica la base en esta misma conexión antes de consultar trabajadores.
        var activeDatabaseName = await SqlServerDatabaseChecker.ReadDatabaseNameAsync(connection);
        var rowsRead = localResult.ValidRows.Count + localResult.RejectedRows.Count;
        if (!SqlServerDatabaseChecker.IsExpectedDatabaseName(activeDatabaseName))
        {
            return new AttendanceDatabaseValidationResult(
                false,
                activeDatabaseName,
                rowsRead,
                Array.Empty<EligibleDatabaseMark>(),
                localResult.RejectedRows,
                Array.Empty<RejectedCsvRow>());
        }

        var eligibleRows = new List<EligibleDatabaseMark>();
        var databaseRejectedRows = new List<RejectedCsvRow>();

        foreach (var mark in localResult.ValidRows)
        {
            var worker = await FindWorkerAsync(connection, mark.Rut);
            var initialDecision = AttendanceDatabaseClassifier.Classify(worker, duplicateMarkExists: false);
            if (initialDecision != AttendanceDatabaseDecision.Eligible)
            {
                databaseRejectedRows.Add(ToRejection(mark, initialDecision));
                continue;
            }

            var duplicateExists = await MarkExistsAsync(connection, worker!, mark);
            var decision = AttendanceDatabaseClassifier.Classify(worker, duplicateExists);
            if (decision == AttendanceDatabaseDecision.Eligible)
            {
                eligibleRows.Add(new EligibleDatabaseMark(mark, worker!.TrabajadorId));
            }
            else
            {
                databaseRejectedRows.Add(ToRejection(mark, decision));
            }
        }

        return new AttendanceDatabaseValidationResult(
            true,
            activeDatabaseName,
            rowsRead,
            eligibleRows.AsReadOnly(),
            localResult.RejectedRows,
            databaseRejectedRows.AsReadOnly());
    }

    private static async Task<DatabaseWorker?> FindWorkerAsync(SqlConnection connection, string normalizedRut)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TrabajadorId, EmpresaId, Activo
            FROM dbo.Trabajador
            WHERE Rut = @Rut;
            """;
        command.Parameters.Add("@Rut", SqlDbType.VarChar, 12).Value = normalizedRut;

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new DatabaseWorker(
            reader.GetInt32(0),
            reader.GetInt32(1),
            reader.GetBoolean(2));
    }

    private static async Task<bool> MarkExistsAsync(
        SqlConnection connection,
        DatabaseWorker worker,
        AttendanceMark mark)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM dbo.Marcacion
                WHERE TrabajadorId = @TrabajadorId
                  AND FechaHora = @FechaHora
                  AND Tipo = @Tipo
            ) THEN 1 ELSE 0 END AS BIT);
            """;

        command.Parameters.Add("@TrabajadorId", SqlDbType.Int).Value = worker.TrabajadorId;

        var dateParameter = command.Parameters.Add("@FechaHora", SqlDbType.DateTime2);
        dateParameter.Scale = 0;
        dateParameter.Value = mark.FechaHora;

        command.Parameters.Add("@Tipo", SqlDbType.Char, 1).Value = mark.Tipo.ToString();

        var result = await command.ExecuteScalarAsync();
        return result is bool exists && exists;
    }

    private static RejectedCsvRow ToRejection(AttendanceMark mark, AttendanceDatabaseDecision decision) =>
        new(mark.LineNumber, mark.RutOriginal, AttendanceDatabaseClassifier.GetRejectionReason(decision));
}
