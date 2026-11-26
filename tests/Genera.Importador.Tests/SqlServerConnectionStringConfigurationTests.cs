using Genera.Importador.Database;

namespace Genera.Importador.Tests;

public sealed class SqlServerConnectionStringConfigurationTests
{
    [Fact]
    public void LoadsGeneraConnectionStringFromAppSettings()
    {
        const string configuration = """
            {
              "ConnectionStrings": {
                "Genera": "Server=localhost;Database=PruebaGenera;Integrated Security=True;"
              }
            }
            """;

        var loaded = TryLoad(configuration, out var connectionString);

        Assert.True(loaded);
        Assert.Equal("Server=localhost;Database=PruebaGenera;Integrated Security=True;", connectionString);
    }

    [Theory]
    [InlineData("{\"Other\":{\"Genera\":\"Server=localhost;Database=PruebaGenera;\"}}")]
    [InlineData("{\"ConnectionStrings\":{}}")]
    [InlineData("{\"ConnectionStrings\":{\"Genera\":\" \"}}")]
    [InlineData("{ configuración inválida }")]
    public void ReturnsGenericFailureForMissingBlankOrInvalidConfiguration(string configuration)
    {
        var loaded = TryLoad(configuration, out var connectionString);

        Assert.False(loaded);
        Assert.Equal(string.Empty, connectionString);
    }

    [Fact]
    public void ReturnsGenericFailureWhenConfigurationFileDoesNotExist()
    {
        var path = Path.Combine(Path.GetTempPath(), $"genera-missing-{Guid.NewGuid():N}.json");

        var loaded = SqlServerConnectionStringConfiguration.TryLoad(path, out var connectionString);

        Assert.False(loaded);
        Assert.Equal(string.Empty, connectionString);
    }

    private static bool TryLoad(string configuration, out string connectionString)
    {
        var path = Path.Combine(Path.GetTempPath(), $"genera-settings-{Guid.NewGuid():N}.json");

        try
        {
            File.WriteAllText(path, configuration);
            return SqlServerConnectionStringConfiguration.TryLoad(path, out connectionString);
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
