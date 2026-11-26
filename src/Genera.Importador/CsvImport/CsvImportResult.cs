namespace Genera.Importador.CsvImport;

public sealed record AttendanceMark(
    int LineNumber,
    string Rut,
    DateTime FechaHora,
    char Tipo,
    string Origen,
    string RutOriginal);

public sealed record RejectedCsvRow(
    int LineNumber,
    string RutOriginal,
    string Reason);

public sealed record CsvImportResult(
    IReadOnlyList<AttendanceMark> ValidRows,
    IReadOnlyList<RejectedCsvRow> RejectedRows);
