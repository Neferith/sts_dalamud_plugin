using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Sts.Api.Services;
using System;
using System.IO;
using Xunit;

namespace Sts.Api.Tests.Api;

public sealed class DataServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dataFilePath;

    public DataServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"sts-test-{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
        _dataFilePath = Path.Combine(_tempDir, "data.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private IConfiguration MakeConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Sts:DataFilePath"] = _dataFilePath,
        })
        .Build();

    private static DataService MakeService(IConfiguration config)
        => new(config, NullLogger<DataService>.Instance);

    [Fact]
    public void Constructor_MalformedJson_ShouldThrow()
    {
        // Arrange
        File.WriteAllText(_dataFilePath, "{ this is not valid json !!!");

        // Act / Assert
        var act = () => MakeService(MakeConfig());
        act.Should().Throw<System.Text.Json.JsonException>();
    }

    [Fact]
    public void Constructor_ValidJson_KeepsContentUnchanged()
    {
        // Arrange
        const string content = """
            {
              "jobs": [{ "id": "war", "name": "Guerrier" }],
              "traits": [],
              "abilities": [],
              "actions": []
            }
            """;
        File.WriteAllText(_dataFilePath, content);

        // Act
        var service = MakeService(MakeConfig());

        // Assert
        service.GetRawJson().Should().Be(content);
    }

    /// <summary>Le format de la 25.5 est figé : l'API doit démarrer avec, même quand le modèle du domaine change.</summary>
    [Fact]
    public void Constructor_FormatDeLa25_5_Accepte()
    {
        const string content = """
            {
              "traits": [{ "id": "t", "usageLimit": "OncePerEvent", "effects": [{ "type": "BonusSuccess", "value": 1, "context": "attaque" }] }],
              "abilities": [{ "id": "c", "usageLimit": "OncePerCombat", "levels": [{ "level": 1, "description": "" }] }]
            }
            """;
        File.WriteAllText(_dataFilePath, content);

        MakeService(MakeConfig()).GetRawJson().Should().Be(content);
    }

    /// <summary>Le vrai fichier livré avec l'API se lit.</summary>
    [Fact]
    public void Constructor_FichierLivre_Accepte()
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "data.json"), _dataFilePath);

        MakeService(MakeConfig()).GetRawJson().Should().Contain("\"usageLimit\": \"OncePerCombat\"");
    }

    [Fact]
    public void Constructor_NullJsonContent_ShouldThrow()
    {
        // Arrange — le fichier contient le littéral JSON "null"
        File.WriteAllText(_dataFilePath, "null");

        // Act / Assert
        var act = () => MakeService(MakeConfig());
        act.Should().Throw<System.Text.Json.JsonException>();
    }

    [Fact]
    public void Constructor_NoFile_ShouldThrow()
    {
        // Arrange — aucun fichier créé

        // Act / Assert
        var act = () => MakeService(MakeConfig());
        act.Should().Throw<FileNotFoundException>()
            .WithMessage($"*{ _dataFilePath }*");
    }
}
