namespace Genera.Importador.CsvImport;

public static class ChileanRut
{
    public static bool TryNormalize(string? value, out string normalized, out string reason)
    {
        normalized = string.Empty;
        reason = "Debe tener formato cuerpo-dígito verificador.";

        if (string.IsNullOrWhiteSpace(value))
        {
            reason = "El RUT es obligatorio.";
            return false;
        }

        var rut = value.Trim();
        var separatorIndex = rut.IndexOf('-');
        if (separatorIndex <= 0 || separatorIndex != rut.LastIndexOf('-'))
        {
            return false;
        }

        var body = rut[..separatorIndex];
        var verifierText = rut[(separatorIndex + 1)..];
        if (verifierText.Length != 1 || !IsVerifierCharacter(verifierText[0]))
        {
            reason = "El dígito verificador debe ser un solo dígito o K.";
            return false;
        }

        if (!TryRemoveThousandsSeparators(body, out var digits))
        {
            reason = "El cuerpo del RUT debe contener solo dígitos y puntos de miles válidos.";
            return false;
        }

        // Los ceros iniciales no cambian el módulo 11 y no forman parte del RUT canónico.
        digits = digits.TrimStart('0');
        if (digits.Length == 0)
        {
            digits = "0";
        }

        var expectedVerifier = CalculateVerifier(digits);
        var actualVerifier = char.ToUpperInvariant(verifierText[0]);
        if (actualVerifier != expectedVerifier)
        {
            reason = "El dígito verificador no corresponde al cuerpo del RUT.";
            return false;
        }

        normalized = $"{digits}-{expectedVerifier}";
        reason = string.Empty;
        return true;
    }

    private static bool TryRemoveThousandsSeparators(string body, out string digits)
    {
        digits = string.Empty;

        if (body.Length == 0)
        {
            return false;
        }

        if (!body.Contains('.'))
        {
            if (!body.All(IsAsciiDigit))
            {
                return false;
            }

            digits = body;
            return true;
        }

        var groups = body.Split('.');
        if (groups[0].Length is < 1 or > 3 ||
            !groups[0].All(IsAsciiDigit) ||
            groups.Skip(1).Any(group => group.Length != 3 || !group.All(IsAsciiDigit)))
        {
            return false;
        }

        digits = string.Concat(groups);
        return true;
    }

    private static char CalculateVerifier(string digits)
    {
        var sum = 0;
        var multiplier = 2;

        for (var index = digits.Length - 1; index >= 0; index--)
        {
            sum += (digits[index] - '0') * multiplier;
            multiplier = multiplier == 7 ? 2 : multiplier + 1;
        }

        return (11 - sum % 11) switch
        {
            11 => '0',
            10 => 'K',
            var verifier => (char)('0' + verifier)
        };
    }

    private static bool IsVerifierCharacter(char value) =>
        IsAsciiDigit(value) || value is 'K' or 'k';

    private static bool IsAsciiDigit(char value) => value is >= '0' and <= '9';
}
