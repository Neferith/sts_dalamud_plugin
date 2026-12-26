using System;
using System.IO;
using System.Threading.Tasks;
using FluentAssertions;
using Sts.Domain.Character;
using STSPlugin.Services;
using Xunit;

namespace STSPlugin.Tests.Services;

/// <summary>Tests de l'envoi d'un portrait, sur un dossier temporaire.</summary>
public sealed class PortraitUploaderTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly Character _character = new();
    private readonly FakeUpload _upload = new();

    /// <summary>Prépare le dossier.</summary>
    public PortraitUploaderTests() => Directory.CreateDirectory(_directory);

    /// <summary>Un fichier disparu est refusé sans envoi.</summary>
    [Fact]
    public async Task UploadAsync_FichierAbsent_Refuse()
    {
        var error = await PortraitUploader.UploadAsync(Path.Combine(_directory, "absent.png"), _character, _upload);

        error.Should().Be("Fichier introuvable.");
        _upload.FileName.Should().BeNull();
    }

    /// <summary>Un fichier trop lourd est refusé sans envoi.</summary>
    [Fact]
    public async Task UploadAsync_FichierTropLourd_Refuse()
    {
        var error = await PortraitUploader.UploadAsync(
            CreateFile(CharacterImageRules.MaxFileSizeBytes + 1), _character, _upload);

        error.Should().Be("Le fichier ne doit pas dépasser 5 Mo.");
        _upload.FileName.Should().BeNull();
    }

    /// <summary>Un succès note l'adresse du portrait dans la fiche.</summary>
    [Fact]
    public async Task UploadAsync_Succes_NoteLAdresse()
    {
        var error = await PortraitUploader.UploadAsync(
            CreateFile(CharacterImageRules.MaxFileSizeBytes), _character, _upload);

        error.Should().BeNull();
        _upload.FileName.Should().Be("portrait.png");
        _upload.CharacterId.Should().Be(_character.Id);
        _character.ImageUrl.Should().Be("/image");
    }

    /// <summary>Un refus du site est transmis et la fiche ne change pas.</summary>
    [Fact]
    public async Task UploadAsync_RefusDuSite_TransmetLeMotif()
    {
        _upload.Result = (null, "Format non supporté.");

        var error = await PortraitUploader.UploadAsync(CreateFile(10), _character, _upload);

        error.Should().Be("Format non supporté.");
        _character.ImageUrl.Should().BeNull();
    }

    /// <inheritdoc/>
    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private string CreateFile(long length)
    {
        var path = Path.Combine(_directory, "portrait.png");
        using var file = File.Create(path);
        file.SetLength(length);
        return path;
    }

    private sealed class FakeUpload : IUploadCharacterImageUseCase
    {
        public (string? ImageUrl, string? Error) Result { get; set; } = ("/image", null);

        public string? FileName { get; private set; }

        public Guid CharacterId { get; private set; }

        public Task<(string? ImageUrl, string? Error)> ExecuteAsync(Guid characterId, Stream stream, string fileName)
        {
            CharacterId = characterId;
            FileName = fileName;
            return Task.FromResult(Result);
        }
    }
}
