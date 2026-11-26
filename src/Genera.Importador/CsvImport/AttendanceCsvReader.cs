using System.Globalization;
using System.Text;

namespace Genera.Importador.CsvImport;

public static class AttendanceCsvReader
{
    private const string ExpectedHeader = "rut;fecha_hora;tipo;origen";
    private const string DateFormat = "yyyy-MM-dd HH:mm:ss";

    public static CsvImportResult Read(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        var header = reader.ReadLine();
        if (header is null)
        {
            throw new InvalidDataException($"El CSV está vacío; se esperaba el encabezado '{ExpectedHeader}'.");
        }

        if (header.StartsWith('\uFEFF'))
        {
            header = header[1..];
        }

        if (!string.Equals(header, ExpectedHeader, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Encabezado inválido. Se esperaba exactamente '{ExpectedHeader}'.");
        }

        var validRows = new List<AttendanceMark>();
        var rejectedRows = new List<RejectedCsvRow>();
        // La primera fila válida gana; origen no forma parte de la identidad de una marcación.
        var firstLineByMark = new Dictionary<(string Rut, DateTime FechaHora, char Tipo), int>();
        var lineNumber = 1;

        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (!TrySplitCsvRow(line, out var fields, out var csvError))
            {
                rejectedRows.Add(new RejectedCsvRow(
                    lineNumber,
                    fields.FirstOrDefault() ?? string.Empty,
                    $"Formato CSV inválido: {csvError}"));
                continue;
            }

            var originalRut = fields.FirstOrDefault() ?? string.Empty;
            if (fields.Length != 4)
            {
                rejectedRows.Add(new RejectedCsvRow(
                    lineNumber,
                    originalRut,
                    $"La fila debe tener 4 campos; se encontraron {fields.Length}."));
                continue;
            }

            if (!ChileanRut.TryNormalize(fields[0], out var normalizedRut, out var rutError))
            {
                rejectedRows.Add(new RejectedCsvRow(lineNumber, originalRut, $"RUT inválido: {rutError}"));
                continue;
            }

            if (!DateTime.TryParseExact(
                    fields[1],
                    DateFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var fechaHora))
            {
                rejectedRows.Add(new RejectedCsvRow(
                    lineNumber,
                    originalRut,
                    $"fecha_hora debe tener el formato exacto {DateFormat}."));
                continue;
            }

            if (fields[2] is not ("E" or "S"))
            {
                rejectedRows.Add(new RejectedCsvRow(lineNumber, originalRut, "tipo debe ser exactamente E o S."));
                continue;
            }

            var tipo = fields[2][0];
            var markKey = (normalizedRut, fechaHora, tipo);
            if (firstLineByMark.TryGetValue(markKey, out var firstLine))
            {
                rejectedRows.Add(new RejectedCsvRow(
                    lineNumber,
                    originalRut,
                    $"Marcación duplicada; la primera aparición válida está en la línea {firstLine}."));
                continue;
            }

            firstLineByMark.Add(markKey, lineNumber);
            // Origen se conserva como valor CSV decodificado, sin recortar ni normalizar.
            validRows.Add(new AttendanceMark(lineNumber, normalizedRut, fechaHora, tipo, fields[3], originalRut));
        }

        return new CsvImportResult(validRows.AsReadOnly(), rejectedRows.AsReadOnly());
    }

    private static bool TrySplitCsvRow(string line, out string[] fields, out string error)
    {
        var parsedFields = new List<string>();
        var currentField = new StringBuilder();
        var insideQuotes = false;
        var quoteClosed = false;

        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];

            if (insideQuotes)
            {
                if (character != '"')
                {
                    currentField.Append(character);
                    continue;
                }

                if (index + 1 < line.Length && line[index + 1] == '"')
                {
                    currentField.Append('"');
                    index++;
                }
                else
                {
                    insideQuotes = false;
                    quoteClosed = true;
                }

                continue;
            }

            if (quoteClosed)
            {
                if (character == ';')
                {
                    parsedFields.Add(currentField.ToString());
                    currentField.Clear();
                    quoteClosed = false;
                    continue;
                }

                fields = BuildPartialFields(parsedFields, currentField);
                error = "hay caracteres después de cerrar un campo entre comillas.";
                return false;
            }

            if (character == ';')
            {
                parsedFields.Add(currentField.ToString());
                currentField.Clear();
            }
            else if (character == '"' && currentField.Length == 0)
            {
                insideQuotes = true;
            }
            else if (character == '"')
            {
                fields = BuildPartialFields(parsedFields, currentField);
                error = "una comilla debe delimitar el campo completo.";
                return false;
            }
            else
            {
                currentField.Append(character);
            }
        }

        if (insideQuotes)
        {
            fields = BuildPartialFields(parsedFields, currentField);
            error = "hay un campo entre comillas sin cerrar.";
            return false;
        }

        parsedFields.Add(currentField.ToString());
        fields = parsedFields.ToArray();
        error = string.Empty;
        return true;
    }

    private static string[] BuildPartialFields(List<string> parsedFields, StringBuilder currentField)
    {
        var fields = new string[parsedFields.Count + 1];
        parsedFields.CopyTo(fields, 0);
        fields[^1] = currentField.ToString();
        return fields;
    }
}
