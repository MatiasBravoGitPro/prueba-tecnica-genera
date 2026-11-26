using System.Text;
using Genera.Importador.CsvImport;

namespace Genera.Importador;

public static class RejectedRowsCsvWriter
{
    public const string Header = "linea;rut;motivo";

    public static async Task WriteAsync(string path, IEnumerable<RejectedCsvRow> rejectedRows)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(rejectedRows);

        await using var writer = new StreamWriter(
            path,
            append: false,
            encoding: new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        await writer.WriteLineAsync(Header);

        foreach (var rejectedRow in rejectedRows)
        {
            await writer.WriteLineAsync(string.Join(';',
                rejectedRow.LineNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Escape(rejectedRow.RutOriginal),
                Escape(rejectedRow.Reason)));
        }
    }

    private static string Escape(string value)
    {
        if (!value.Contains(';') && !value.Contains('"') && !value.Contains('\r') && !value.Contains('\n'))
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
