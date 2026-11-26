using System.Text.Json;

namespace Genera.Importador.Database;

public static class SqlServerConnectionStringConfiguration
{
    private const string ConfigurationFileName = "appsettings.json";

    public static bool TryLoad(out string connectionString) =>
        TryLoad(Path.Combine(AppContext.BaseDirectory, ConfigurationFileName), out connectionString);

    public static bool TryLoad(string configurationPath, out string connectionString)
    {
        connectionString = string.Empty;
        if (string.IsNullOrWhiteSpace(configurationPath))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(
                File.ReadAllText(configurationPath),
                new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip
                });

            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("ConnectionStrings", out var connectionStrings) ||
                connectionStrings.ValueKind != JsonValueKind.Object ||
                !connectionStrings.TryGetProperty("Genera", out var generaConnection) ||
                generaConnection.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var configuredValue = generaConnection.GetString();
            if (string.IsNullOrWhiteSpace(configuredValue))
            {
                return false;
            }

            connectionString = configuredValue;
            return true;
        }
        catch (Exception)
        {
            // Se devuelve un fallo genérico; el error podría exponer contenido de configuración.
            return false;
        }
    }
}
