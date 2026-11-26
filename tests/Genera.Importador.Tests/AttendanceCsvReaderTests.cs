using Genera.Importador.CsvImport;

namespace Genera.Importador.Tests;

public sealed class AttendanceCsvReaderTests
{
    private const string Header = "rut;fecha_hora;tipo;origen";

    [Fact]
    public void ReadsValidRowNormalizesRutAndPreservesOrigin()
    {
        var result = Read("12.345.678-5;2026-09-16 08:02:00;E;\" APP;terminal \"\"A\"\" \"");

        var row = Assert.Single(result.ValidRows);
        Assert.Empty(result.RejectedRows);
        Assert.Equal(2, row.LineNumber);
        Assert.Equal("12345678-5", row.Rut);
        Assert.Equal("12.345.678-5", row.RutOriginal);
        Assert.Equal(new DateTime(2026, 9, 16, 8, 2, 0), row.FechaHora);
        Assert.Equal('E', row.Tipo);
        Assert.Equal(" APP;terminal \"A\" ", row.Origen);
    }

    [Fact]
    public void RemovesLeadingZerosAndUppercasesRutVerifier()
    {
        var result = Read("0012345678-5;2026-09-16 08:02:00;S;RELOJ");

        Assert.Equal("12345678-5", Assert.Single(result.ValidRows).Rut);
    }

    [Fact]
    public void NormalizesLowercaseKVerifier()
    {
        var result = Read("11.223.344-k;2026-09-16 08:02:00;E;RELOJ");

        Assert.Equal("11223344-K", Assert.Single(result.ValidRows).Rut);
    }

    [Fact]
    public void RejectsRutWithInvalidModulo11VerifierAndReturnsOriginalValue()
    {
        var result = Read("12.345.678-1;2026-09-16 08:02:00;E;RELOJ");

        var rejected = Assert.Single(result.RejectedRows);
        Assert.Equal("12.345.678-1", rejected.RutOriginal);
        Assert.Contains("dígito verificador", rejected.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("2026-9-16 08:02:00")]
    [InlineData("2026-02-30 08:02:00")]
    public void RejectsDateThatDoesNotMatchExactFormatOrCalendar(string date)
    {
        var result = Read($"12.345.678-5;{date};E;RELOJ");

        var rejected = Assert.Single(result.RejectedRows);
        Assert.Equal(2, rejected.LineNumber);
        Assert.Contains("formato exacto yyyy-MM-dd HH:mm:ss", rejected.Reason);
    }

    [Theory]
    [InlineData("e")]
    [InlineData("X")]
    public void RejectsTypeOtherThanUppercaseEOrS(string type)
    {
        var result = Read($"12.345.678-5;2026-09-16 08:02:00;{type};RELOJ");

        var rejected = Assert.Single(result.RejectedRows);
        Assert.Equal("12.345.678-5", rejected.RutOriginal);
        Assert.Contains("tipo", rejected.Reason);
    }

    [Fact]
    public void RejectsRowWithUnexpectedNumberOfFields()
    {
        var result = Read("12.345.678-5;2026-09-16 08:02:00;E");

        var rejected = Assert.Single(result.RejectedRows);
        Assert.Contains("4 campos", rejected.Reason);
        Assert.Equal("12.345.678-5", rejected.RutOriginal);
    }

    [Fact]
    public void IgnoresBlankLinesAndKeepsOriginalPhysicalLineNumbers()
    {
        var csv = string.Join(Environment.NewLine,
            Header,
            string.Empty,
            "   ",
            "12.345.678-5;2026-09-16 08:02:00;E;RELOJ",
            string.Empty,
            "12.345.678-5;2026-09-16 08:02:00;X;RELOJ");

        var result = AttendanceCsvReader.Read(new StringReader(csv));

        Assert.Equal(4, Assert.Single(result.ValidRows).LineNumber);
        Assert.Equal(6, Assert.Single(result.RejectedRows).LineNumber);
    }

    [Fact]
    public void RejectsDuplicateMarkWithDifferentOriginAndKeepsFirstRow()
    {
        var csv = string.Join(Environment.NewLine,
            Header,
            "12.345.678-5;2026-09-16 08:02:00;E;RELOJ",
            "12.345.678-5;2026-09-16 08:02:00;E;APP");

        var result = AttendanceCsvReader.Read(new StringReader(csv));

        var accepted = Assert.Single(result.ValidRows);
        var rejected = Assert.Single(result.RejectedRows);
        Assert.Equal(2, accepted.LineNumber);
        Assert.Equal("RELOJ", accepted.Origen);
        Assert.Equal(3, rejected.LineNumber);
        Assert.Equal("12.345.678-5", rejected.RutOriginal);
        Assert.Contains("línea 2", rejected.Reason);
    }

    [Fact]
    public void DuplicateRejectionUsesPhysicalLineNumberAfterBlankLines()
    {
        var csv = string.Join(Environment.NewLine,
            Header,
            string.Empty,
            "12.345.678-5;2026-09-16 08:02:00;E;RELOJ",
            "   ",
            "12.345.678-5;2026-09-16 08:02:00;E;APP");

        var result = AttendanceCsvReader.Read(new StringReader(csv));

        var rejected = Assert.Single(result.RejectedRows);
        Assert.Equal(5, rejected.LineNumber);
        Assert.Contains("línea 3", rejected.Reason);
    }

    [Fact]
    public void TreatsRutVariantsWithSameNormalizedValueAsDuplicates()
    {
        var csv = string.Join(Environment.NewLine,
            Header,
            "12.345.678-5;2026-09-16 08:02:00;E;RELOJ",
            "0012345678-5;2026-09-16 08:02:00;E;APP");

        var result = AttendanceCsvReader.Read(new StringReader(csv));

        Assert.Equal("12345678-5", Assert.Single(result.ValidRows).Rut);
        var rejected = Assert.Single(result.RejectedRows);
        Assert.Equal("0012345678-5", rejected.RutOriginal);
        Assert.Contains("línea 2", rejected.Reason);
    }

    [Fact]
    public void DoesNotTreatDifferentTypesAsDuplicates()
    {
        var csv = string.Join(Environment.NewLine,
            Header,
            "12.345.678-5;2026-09-16 08:02:00;E;RELOJ",
            "12.345.678-5;2026-09-16 08:02:00;S;APP");

        var result = AttendanceCsvReader.Read(new StringReader(csv));

        Assert.Equal(2, result.ValidRows.Count);
        Assert.Empty(result.RejectedRows);
    }

    [Fact]
    public void RejectsMalformedQuotedCsvRowWithLineAndRut()
    {
        var result = Read("12.345.678-5;2026-09-16 08:02:00;E;\"RELOJ");

        var rejected = Assert.Single(result.RejectedRows);
        Assert.Equal(2, rejected.LineNumber);
        Assert.Equal("12.345.678-5", rejected.RutOriginal);
        Assert.Contains("CSV inválido", rejected.Reason);
    }

    [Fact]
    public void RequiresExpectedHeader()
    {
        using var reader = new StringReader("Rut;fecha_hora;tipo;origen");

        var exception = Assert.Throws<InvalidDataException>(() => AttendanceCsvReader.Read(reader));

        Assert.Contains("Encabezado inválido", exception.Message);
    }

    private static CsvImportResult Read(string row) =>
        AttendanceCsvReader.Read(new StringReader($"{Header}{Environment.NewLine}{row}"));
}
