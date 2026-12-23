using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Windows;
using Xunit;

namespace SceneLog.Tests.Windows;

/// <summary>
/// Tests de l'étiquette « à qui est l'alias » du panneau (retouche 8.3) : toujours
/// le VRAI nom ; le monde est ajouté (en #B9B9C2 dans la fenêtre) s'il existe un
/// homonyme dans la scène.
/// </summary>
public sealed class PersonNameLabelTests
{
    private static Speaker S(string name, string? world) => new(name, world);

    [Fact]
    public void Info_SansHomonyme_VraiNomSeul()
    {
        var aria = S("Aria Volte", "Ragnarok");
        var bruno = S("Bruno Dag", "Lich");
        var scene = new Scene { Speakers = [aria, bruno] };

        var info = PersonNameLabel.Info(scene, aria);

        info.Name.Should().Be("Aria Volte");
        info.HasHomonym.Should().BeFalse();
    }

    [Fact]
    public void Info_AvecHomonyme_MondePourDistinguer()
    {
        var ariaR = S("Aria Volte", "Ragnarok");
        var ariaL = S("Aria Volte", "Lich");
        var scene = new Scene { Speakers = [ariaR, ariaL] };

        var infoR = PersonNameLabel.Info(scene, ariaR);
        var infoL = PersonNameLabel.Info(scene, ariaL);

        infoR.HasHomonym.Should().BeTrue();
        infoR.World.Should().Be("Ragnarok");
        infoL.HasHomonym.Should().BeTrue();
        infoL.World.Should().Be("Lich");
        // Le vrai nom reste le vrai nom, jamais l'alias.
        infoR.Name.Should().Be("Aria Volte");
    }

    [Fact]
    public void Info_MemePersonneDansLaListe_PasUnHomonyme()
    {
        var aria = S("Aria Volte", "Ragnarok");
        var scene = new Scene { Speakers = [aria] };

        PersonNameLabel.Info(scene, aria).HasHomonym.Should().BeFalse();
    }
}
