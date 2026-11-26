using Genera.Importador;
using Genera.Importador.CsvImport;

namespace Genera.Importador.Tests;

public sealed class RejectedRowsCsvWriterTests
{
    [Fact]
    public async Task WritesHeaderAndEscapesFieldsContainingCsvSpecialCharacters()
    {
        var path = Path.Combine(Path.GetTempPath(), $"genera-rechazos-{Guid.NewGuid():N}.csv");

        try
        {
            await RejectedRowsCsvWriter.WriteAsync(
                path,
                [new RejectedCsvRow(7, "RUT;original", "Motivo \"claro\"; revisar")]);

            var lines = await File.ReadAllLinesAsync(path);

            Assert.Equal("linea;rut;motivo", lines[0]);
            Assert.Equal("7;\"RUT;original\";\"Motivo \"\"claro\"\"; revisar\"", lines[1]);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task WritesHeaderWhenThereAreNoRejectedRows()
    {
        var path = Path.Combine(Path.GetTempPath(), $"genera-rechazos-{Guid.NewGuid():N}.csv");

        try
        {
            await RejectedRowsCsvWriter.WriteAsync(path, []);

            var contents = await File.ReadAllTextAsync(path);

            Assert.Equal("linea;rut;motivo", contents.TrimEnd('\r', '\n'));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
