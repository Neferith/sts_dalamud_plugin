using FluentAssertions;
using Sts.Admin.Models;
using Sts.Domain;
using Sts.Domain.DataSource;
using Xunit;

namespace Sts.Api.Tests.Admin;

/// <summary>Tests de la saisie des effets de trait.</summary>
public class TraitEffectFormTests
{
    /// <summary>Un effet se lit d'un coup d'œil dans la liste.</summary>
    [Theory]
    [InlineData("Successes", 1, null, null, "Réussites +1")]
    [InlineData("Successes", -2, "OnZero", null, "Réussites -2, si un 0 sort")]
    [InlineData("Threshold", -1, "OnReroll", null, "Palier -1, au reroll")]
    [InlineData("RollMode", 0, null, "Desavantage", "Mode de jet : désavantage")]
    [InlineData("Manual", 0, null, null, "Géré à la main")]
    [InlineData("ReplacementDie", 3, "OnFailure", null, "Dé de remplacement : dé 3, sans réussite")]
    [InlineData("Soin", 1, null, null, "Soin +1")]
    public void Describe_ResumeLEffet(string type, int value, string? trigger, string? mode, string expected)
        => TraitEffectForm.Describe(new() { Type = type, Value = value, Trigger = trigger, ForcedMode = mode }).Should().Be(expected);

    /// <summary>Changer de type retire ce que le nouveau ne permet pas : l'API refuserait l'effet.</summary>
    [Fact]
    public void ChangeType_RetireCeQuiNaPlusDeSens()
    {
        var effect = new TraitEffectData { Type = "Successes", Value = 1, Trigger = "OnReroll" };

        TraitEffectForm.ChangeType(effect, "Threshold");
        effect.Trigger.Should().Be("OnReroll", "le palier peut aussi changer au reroll");
        TraitEffectForm.ChangeType(effect, "RollMode");
        effect.Trigger.Should().BeNull();
        effect.Value.Should().Be(0);
        effect.ForcedMode = "Avantage";
        TraitEffectForm.ChangeType(effect, "Rerolls");
        effect.ForcedMode.Should().BeNull();

        TraitEffectForm.ChangeType(effect, "ReplacementDie");
        effect.Trigger.Should().Be("OnFailure", "c'est son seul moment possible");
        effect.Value.Should().BeGreaterThan(1);
        TraitEffectForm.ChangeType(effect, "BonusesOf");
        effect.From = "defense";
        effect.Trigger.Should().BeNull();
        TraitEffectForm.Describe(effect).Should().Be("Réussites d'un autre type : defense");
        TraitEffectForm.ChangeType(effect, "Successes");
        effect.From.Should().BeNull();
    }

    /// <summary>« À chaque jet » est la valeur par défaut : elle ne s'écrit pas.</summary>
    [Fact]
    public void ChangeTrigger_AChaqueJet_Null()
    {
        var effect = new TraitEffectData { Type = "Successes" };

        TraitEffectForm.ChangeTrigger(effect, nameof(EffectTrigger.OnZero));
        effect.Trigger.Should().Be("OnZero");
        TraitEffectForm.ChangeTrigger(effect, nameof(EffectTrigger.Always));
        effect.Trigger.Should().BeNull();
    }
}
