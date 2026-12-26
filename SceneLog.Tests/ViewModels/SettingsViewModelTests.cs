using FluentAssertions;
using SceneLog.Domain.Models;
using SceneLog.Tests.Fakes;
using SceneLog.ViewModels;
using Xunit;

namespace SceneLog.Tests.ViewModels;

/// <summary>Tests de SettingsViewModel : remplacement des listes et sauvegardes.</summary>
public sealed class SettingsViewModelTests
{
    [Fact]
    public void Canaux_ActivationEtDesactivation_RemplacentLaListeSansModifierLesAnciennes()
    {
        var settings = new SceneSettings { EnabledChannels = [SceneChannel.Say] };
        var store = new FakeSettingsStore(settings);
        var useCase = new FakeSetBufferMinutesUseCase();
        var vm = new SettingsViewModel(store, useCase);
        var initial = settings.EnabledChannels!;

        vm.IsChannelEnabled(SceneChannel.Say).Should().BeTrue();
        vm.IsChannelEnabled(SceneChannel.Party).Should().BeFalse();
        vm.SetChannelEnabled(SceneChannel.Party, true);

        settings.EnabledChannels.Should().NotBeSameAs(initial);
        initial.Should().BeEquivalentTo(new[] { SceneChannel.Say });
        settings.EnabledChannels.Should().BeEquivalentTo(
            new[] { SceneChannel.Say, SceneChannel.Party });
        store.SaveCount.Should().Be(1);

        var afterEnable = settings.EnabledChannels!;
        vm.SetChannelEnabled(SceneChannel.Say, false);

        settings.EnabledChannels.Should().NotBeSameAs(afterEnable);
        afterEnable.Should().Contain(SceneChannel.Say);
        settings.EnabledChannels.Should().NotContain(SceneChannel.Say);
        settings.EnabledChannels.Should().Contain(SceneChannel.Party);
        store.SaveCount.Should().Be(2);
    }

    [Fact]
    public void Canaux_ValeurInchangee_NeSauvegardePas()
    {
        var settings = new SceneSettings { EnabledChannels = [SceneChannel.Say] };
        var store = new FakeSettingsStore(settings);
        var vm = new SettingsViewModel(store, new FakeSetBufferMinutesUseCase());
        var initial = settings.EnabledChannels;

        vm.SetChannelEnabled(SceneChannel.Say, true);
        vm.SetChannelEnabled(SceneChannel.Party, false);

        settings.EnabledChannels.Should().BeSameAs(initial);
        store.SaveCount.Should().Be(0);
    }

    [Fact]
    public void BufferMinutes_BorneLaValeur_AppliquePuisSauvegarde()
    {
        var settings = new SceneSettings { BufferMinutes = 10 };
        var store = new FakeSettingsStore(settings);
        var useCase = new FakeSetBufferMinutesUseCase();
        var vm = new SettingsViewModel(store, useCase);

        vm.SetBufferMinutes(125);
        vm.SetBufferMinutes(-5);

        useCase.Requests.Should().Equal(60, 0);
        settings.BufferMinutes.Should().Be(0);
        vm.BufferMinutes.Should().Be(0);
        store.SaveCount.Should().Be(2);
    }

    [Fact]
    public void BufferMinutes_EchecApplication_NeModifieNiNeSauvegardeRien()
    {
        var settings = new SceneSettings { BufferMinutes = 10 };
        var store = new FakeSettingsStore(settings);
        var useCase = new FakeSetBufferMinutesUseCase
        {
            Failure = new IOException("échec application"),
        };
        var vm = new SettingsViewModel(store, useCase);

        var act = () => vm.SetBufferMinutes(20);

        act.Should().Throw<IOException>().WithMessage("échec application");
        useCase.Requests.Should().Equal(20);
        settings.BufferMinutes.Should().Be(10);
        store.SaveCount.Should().Be(0);
    }

    [Fact]
    public void Nettoyage_ChaqueChangementSauvegardeUneSeuleFois()
    {
        var settings = new SceneSettings();
        var store = new FakeSettingsStore(settings);
        var vm = new SettingsViewModel(store, new FakeSetBufferMinutesUseCase());

        vm.KeepRolls = false;
        vm.KeepRolls = false;
        store.SaveCount.Should().Be(1);
        settings.Cleaning.KeepRolls.Should().BeFalse();

        vm.CleanSimpleParentheses = false;
        vm.CleanSimpleParentheses = false;
        store.SaveCount.Should().Be(2);
        settings.Cleaning.CleanSimpleParentheses.Should().BeFalse();
    }
}
