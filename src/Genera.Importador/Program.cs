using Genera.Importador.CsvImport;
using Genera.Importador.Database;
using Genera.Importador;

if (args.Length == 1 && args[0] == "--check-db")
{
    return await CheckDatabaseAsync();
}

if (args.Length == 2 && args[0] == "--validate-db")
{
    return await ValidateDatabaseAsync(args[1]);
}

if (args.Length == 2 && args[0] == "--import")
{
    return await ImportAsync(args[1]);
}

if (args.Length != 1)
{
    Console.Error.WriteLine(
        "Uso: Genera.Importador <ruta-csv> | --check-db | --validate-db <ruta-csv> | --import <ruta-csv>");
    return 2;
}

try
{
    using var reader = File.OpenText(args[0]);
    var result = AttendanceCsvReader.Read(reader);

    Console.WriteLine($"Filas válidas: {result.ValidRows.Count}; rechazadas: {result.RejectedRows.Count}.");

    foreach (var rejectedRow in result.RejectedRows)
    {
        Console.Error.WriteLine(
            $"Línea {rejectedRow.LineNumber}, RUT '{rejectedRow.RutOriginal}': {rejectedRow.Reason}");
    }

    return result.RejectedRows.Count == 0 ? 0 : 1;
}
catch (Exception exception) when (
    exception is IOException or UnauthorizedAccessException or InvalidDataException)
{
    Console.Error.WriteLine($"No se pudo leer el CSV: {exception.Message}");
    return 1;
}

static async Task<int> CheckDatabaseAsync()
{
    if (!SqlServerConnectionStringConfiguration.TryLoad(out var connectionString))
    {
        Console.Error.WriteLine(
            "No se pudo cargar ConnectionStrings:Genera desde appsettings.json.");
        return 2;
    }

    try
    {
        var databaseName = await SqlServerDatabaseChecker.ReadDatabaseNameAsync(connectionString);
        if (SqlServerDatabaseChecker.IsExpectedDatabaseName(databaseName))
        {
            Console.WriteLine($"Conexión comprobada. Base activa: {SqlServerDatabaseChecker.ExpectedDatabaseName}.");
            return 0;
        }

        var observedName = databaseName is null ? "(NULL)" : $"'{databaseName}'";
        Console.Error.WriteLine(
            $"La base activa observada es {observedName}; se esperaba '{SqlServerDatabaseChecker.ExpectedDatabaseName}'.");
        return 1;
    }
    catch (Exception)
    {
        // No se imprime la excepción porque podría revelar detalles de la conexión.
        Console.Error.WriteLine(
            "No se pudo comprobar la conexión a SQL Server; se omitieron los detalles por seguridad.");
        return 1;
    }
}

static async Task<int> ValidateDatabaseAsync(string csvPath)
{
    CsvImportResult localResult;
    try
    {
        using var reader = File.OpenText(csvPath);
        localResult = AttendanceCsvReader.Read(reader);
    }
    catch (Exception exception) when (
        exception is IOException or UnauthorizedAccessException or InvalidDataException)
    {
        Console.Error.WriteLine($"No se pudo leer el CSV: {exception.Message}");
        return 1;
    }

    if (!SqlServerConnectionStringConfiguration.TryLoad(out var connectionString))
    {
        Console.Error.WriteLine(
            "No se pudo cargar ConnectionStrings:Genera desde appsettings.json.");
        return 2;
    }

    AttendanceDatabaseValidationResult result;
    try
    {
        result = await AttendanceDatabaseValidator.ValidateAsync(localResult, connectionString);
    }
    catch (Exception)
    {
        // No se imprime la excepción porque podría revelar detalles de la conexión.
        Console.Error.WriteLine(
            "No se pudo validar contra SQL Server; se omitieron los detalles por seguridad.");
        return 1;
    }

    if (!result.DatabaseConfirmed)
    {
        var observedName = result.ActiveDatabaseName is null ? "(NULL)" : $"'{result.ActiveDatabaseName}'";
        Console.Error.WriteLine(
            $"La base activa observada es {observedName}; se esperaba '{SqlServerDatabaseChecker.ExpectedDatabaseName}'. " +
            "No se consultaron trabajadores.");
        Console.WriteLine(
            $"Filas leídas: {result.RowsRead}; elegibles para insertar: no evaluadas; " +
            $"rechazos locales: {result.LocalRejectedRows.Count}; rechazos en BD: no evaluados.");
        PrintRejectedRows("local", result.LocalRejectedRows);
        return 1;
    }

    var totalRejected = result.LocalRejectedRows.Count + result.DatabaseRejectedRows.Count;
    Console.WriteLine(
        $"Filas leídas: {result.RowsRead}; elegibles para insertar: {result.EligibleRows.Count}; " +
        $"rechazadas: {totalRejected} (locales: {result.LocalRejectedRows.Count}; BD: {result.DatabaseRejectedRows.Count}).");
    PrintRejectedRows("local", result.LocalRejectedRows);
    PrintRejectedRows("BD", result.DatabaseRejectedRows);

    return totalRejected == 0 ? 0 : 1;
}

static void PrintRejectedRows(string source, IEnumerable<RejectedCsvRow> rejectedRows)
{
    foreach (var rejectedRow in rejectedRows)
    {
        Console.Error.WriteLine(
            $"Rechazo {source}: línea {rejectedRow.LineNumber}, RUT '{rejectedRow.RutOriginal}': {rejectedRow.Reason}");
    }
}

static async Task<int> ImportAsync(string csvPath)
{
    CsvImportResult localResult;
    try
    {
        using var reader = File.OpenText(csvPath);
        localResult = AttendanceCsvReader.Read(reader);
    }
    catch (Exception exception) when (
        exception is IOException or UnauthorizedAccessException or InvalidDataException)
    {
        Console.Error.WriteLine($"No se pudo leer el CSV: {exception.Message}");
        return 1;
    }

    if (!SqlServerConnectionStringConfiguration.TryLoad(out var connectionString))
    {
        Console.Error.WriteLine(
            "No se pudo cargar ConnectionStrings:Genera desde appsettings.json.");
        return 2;
    }

    var rejectedRowsPath = Path.Combine(
        Path.GetDirectoryName(Path.GetFullPath(csvPath)) ?? Environment.CurrentDirectory,
        "rechazos.csv");

    AttendanceDatabaseValidationResult result;
    try
    {
        result = await AttendanceImporter.ImportAsync(localResult, connectionString, rejectedRowsPath);
    }
    catch (Exception)
    {
        // No se imprime la excepción para evitar filtrar la cadena ni otros datos de conexión.
        Console.Error.WriteLine(
            "La importación no se completó; ante un error de inserción se revierte la transacción. " +
            "Se omitieron detalles por seguridad.");
        return 1;
    }

    if (!result.DatabaseConfirmed)
    {
        var observedName = result.ActiveDatabaseName is null ? "(NULL)" : $"'{result.ActiveDatabaseName}'";
        Console.Error.WriteLine(
            $"La base activa observada es {observedName}; se esperaba '{SqlServerDatabaseChecker.ExpectedDatabaseName}'. " +
            "No se consultaron trabajadores ni se insertaron filas.");
        Console.WriteLine(
            $"Filas leídas: {result.RowsRead}; aceptadas: no evaluadas; " +
            $"rechazos locales: {result.LocalRejectedRows.Count}; rechazos en BD: no evaluados.");
        PrintRejectedRows("local", result.LocalRejectedRows);
        Console.WriteLine($"Archivo de rechazos: {rejectedRowsPath}");
        return 1;
    }

    var totalRejected = result.LocalRejectedRows.Count + result.DatabaseRejectedRows.Count;
    Console.WriteLine(
        $"Filas leídas: {result.RowsRead}; aceptadas: {result.EligibleRows.Count}; " +
        $"rechazadas: {totalRejected} (locales: {result.LocalRejectedRows.Count}; BD: {result.DatabaseRejectedRows.Count}).");
    PrintRejectedRows("local", result.LocalRejectedRows);
    PrintRejectedRows("BD", result.DatabaseRejectedRows);
    Console.WriteLine($"Archivo de rechazos: {rejectedRowsPath}");

    return totalRejected == 0 ? 0 : 1;
}
