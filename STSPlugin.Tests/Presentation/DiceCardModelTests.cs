using System;
using System.Linq;
using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Dice;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Tests du contenu de la zone de résultat.</summary>
public sealed class DiceCardModelTests
{
    private static readonly DiceCardInput Idle = new(
        EngineState.Idle,
        Result: null,
        RequestedAction: null,
        HasNoResponse: false,
        IsRerollBlocked: false,
        EffectivePalier: 5,
        RerollsLeft: 3,
        RerollsTotal: 3);

    /// <summary>Vérifie l'invitation à lancer, sans résultat.</summary>
    [Fact]
    public void Create_AuRepos_InviteALancer()
    {
        var card = DiceCardModel.Create(Idle);

        card.Title.Should().Be(new DiceCardText("Prêt à lancer", TextTone.Label));
        card.Palier.Should().Be(5);
        card.Dice.Should().Equal(Enumerable.Repeat(new DiceCardDie("–", false), 3));
        card.Messages.Should().Equal(
            new DiceCardText("Choisissez une action ou un jet libre.", TextTone.Muted));
        card.Successes.Should().BeNull();
        card.TraitLine.Should().BeNull();
        card.TraitNames.Should().BeNull();
        card.ModeLine.Should().BeNull();
    }

    /// <summary>Vérifie l'attente du /random, avec et sans action.</summary>
    [Theory]
    [InlineData("Attaque à distance", "Attaque à distance")]
    [InlineData(null, "Jet libre")]
    public void Create_EnAttente_AfficheLActionEtLeDelai(string? action, string title)
    {
        var card = DiceCardModel.Create(Idle with { State = EngineState.WaitingDice, RequestedAction = action });

        card.Title.Should().Be(new DiceCardText(title, TextTone.Normal));
        card.Dice.Should().Equal(Enumerable.Repeat(new DiceCardDie("?", false), 3));
        card.Messages.Should().Equal(
            new DiceCardText("En attente du /random", TextTone.Warning),
            new DiceCardText("Sans réponse après 5 s, vous pourrez relancer.", TextTone.Muted));
        card.Successes.Should().BeNull();
    }

    /// <summary>Vérifie que le premier jet reçu est affiché pendant l'attente du second.</summary>
    [Fact]
    public void Create_EnAttenteDuSecondJet_AfficheLePremier()
    {
        var card = DiceCardModel.Create(Idle with
        {
            State = EngineState.WaitingDice,
            FirstSet = new DiceSet([7, 3, 10]),
        });

        card.Dice.Should().OnlyContain(die => die.Text == "?");
        card.Messages.Should().Equal(
            new DiceCardText("En attente du second /random", TextTone.Warning),
            new DiceCardText("Premier : 7 · 3 · 0", TextTone.Muted));
    }

    /// <summary>Vérifie que seuls les dés attendus sont animés.</summary>
    [Fact]
    public void Create_IsWaiting_SeulementPendantLAttente()
    {
        DiceCardModel.Create(Idle with { State = EngineState.WaitingDice }).IsWaiting.Should().BeTrue();
        DiceCardModel.Create(Idle).IsWaiting.Should().BeFalse();
        DiceCardModel.Create(Idle with { HasNoResponse = true }).IsWaiting.Should().BeFalse();
        DiceCardModel.Create(Idle with { Result = Result([7, 3, 1]) }).IsWaiting.Should().BeFalse();
    }

    /// <summary>Vérifie qu'une nouvelle attente cache le résultat précédent et garde le palier du moteur.</summary>
    [Fact]
    public void Create_EnAttenteApresUnResultat_CacheLeResultat()
    {
        var card = DiceCardModel.Create(Idle with
        {
            State = EngineState.WaitingDice,
            Result = Result([7, 3, 1], palier: 6),
            EffectivePalier = 8,
        });

        card.Dice.Should().OnlyContain(die => die.Text == "?");
        card.Palier.Should().Be(8);
        card.Successes.Should().BeNull();
    }

    /// <summary>Vérifie le message d'un jet initial sans réponse.</summary>
    [Fact]
    public void Create_JetSansReponse_DemandeDeRelancerLAction()
    {
        var card = DiceCardModel.Create(Idle with
        {
            RequestedAction = "Défense",
            Result = Result([7, 3, 1], palier: 6),
            HasNoResponse = true,
            IsRerollBlocked = true,
        });

        card.Title.Text.Should().Be("Défense");
        card.Palier.Should().Be(5);
        card.Dice.Should().OnlyContain(die => die.Text == "?");
        card.Messages.Should().Equal(
            new DiceCardText("Pas de réponse au /random.", TextTone.Warning),
            new DiceCardText("Relancez l'action.", TextTone.Muted));
    }

    /// <summary>Vérifie qu'un reroll sans réponse annonce que le reroll est rendu.</summary>
    [Fact]
    public void Create_RerollSansReponse_AnnonceLeRerollRendu()
    {
        var card = DiceCardModel.Create(Idle with
        {
            RequestedAction = "Défense",
            Result = Result([7, 3, 1], palier: 6),
            HasNoResponse = true,
        });

        card.Messages.Should().Equal(
            new DiceCardText("Pas de réponse au /random.", TextTone.Warning),
            new DiceCardText("Vous pouvez recommencer, rien n'est perdu.", TextTone.Muted));
    }

    /// <summary>Vérifie le titre, le palier du jet, les dés réussis et le 10 affiché 0.</summary>
    [Fact]
    public void Create_Resultat_AfficheLesDesDuJet()
    {
        var card = DiceCardModel.Create(Idle with
        {
            Result = Result([7, 5, 10], palier: 6, action: "Défense"),
            EffectivePalier = 5,
        });

        card.Title.Should().Be(new DiceCardText("Défense", TextTone.Normal));
        card.Palier.Should().Be(6);
        card.Dice.Should().Equal(
            new DiceCardDie("7", true), new DiceCardDie("5", false), new DiceCardDie("0", true));
        card.Messages.Should().BeEmpty();
    }

    /// <summary>Vérifie qu'un dé égal au palier est réussi et qu'un jet sans action est nommé.</summary>
    [Fact]
    public void Create_JetLibre_CompteLeDeEgalAuPalier()
    {
        var card = DiceCardModel.Create(Idle with { Result = Result([5, 4, 1], palier: 5) });

        card.Title.Text.Should().Be("Jet libre");
        card.Dice.Select(die => die.Succeeded).Should().Equal(true, false, false);
    }

    /// <summary>Vérifie le nombre de réussites et sa couleur.</summary>
    [Theory]
    [InlineData(new[] { 1, 2, 3 }, "Aucune réussite", TextTone.Error)]
    [InlineData(new[] { 1, 2, 7 }, "1 réussite", TextTone.Normal)]
    [InlineData(new[] { 1, 8, 7 }, "2 réussites", TextTone.Success)]
    public void Create_Resultat_AfficheLeNombreDeReussites(int[] dice, string text, TextTone tone)
        => DiceCardModel.Create(Idle with { Result = Result(dice) })
            .Successes.Should().Be(new DiceCardText(text, tone));

    /// <summary>Vérifie qu'aucune ligne n'est ajoutée si aucun trait n'a joué.</summary>
    [Fact]
    public void Create_SansTrait_NAjouteAucuneLigne()
    {
        var card = DiceCardModel.Create(Idle with { Result = Result([7, 8, 1]) });

        card.TraitLine.Should().BeNull();
        card.TraitNames.Should().BeNull();
        card.ModeLine.Should().BeNull();
    }

    /// <summary>Vérifie la part des traits, en bonus, en malus et cumulés.</summary>
    [Theory]
    [InlineData(2, 0, "2 aux dés, +2 par les traits et objets")]
    [InlineData(0, 1, "2 aux dés, -1 par les traits et objets")]
    [InlineData(2, 1, "2 aux dés, +2 et -1 par les traits et objets")]
    public void Create_AvecTraits_DetailleLeCompte(int bonus, int malus, string expected)
    {
        var effects = AppliedTraitEffects.None with { BonusSuccesses = bonus, MalusSuccesses = malus };

        DiceCardModel.Create(Idle with { Result = Result([7, 8, 1], effects: effects) })
            .TraitLine.Should().Be(expected);
    }

    /// <summary>Le bonus saisi est compté à part des traits.</summary>
    [Theory]
    [InlineData(0, "2 aux dés, +1 de bonus")]
    [InlineData(2, "2 aux dés, +2 par les traits et objets, +1 de bonus")]
    public void Create_AvecBonus_DetailleLeCompte(int traits, string expected)
    {
        var effects = AppliedTraitEffects.None with { BonusSuccesses = traits };

        DiceCardModel.Create(Idle with { Result = Result([7, 8, 1], effects: effects) with { SuccessBonus = 1 } })
            .TraitLine.Should().Be(expected);
    }

    /// <summary>Un jet raté propose le dé du trait ; pendant l'attente, le bouton disparaît et un seul dé s'affiche.</summary>
    [Fact]
    public void Create_DeDeRemplacement_ProposePuisAttendu()
    {
        var failed = Idle with { Result = Result([1, 2, 3]), Replacement = new("parieur", "Parieur", 3) };

        DiceCardModel.Create(failed).ReplacementLabel.Should().Be("Parieur : lancer un dé 3");
        var waiting = DiceCardModel.Create(failed with { State = EngineState.WaitingDice, PendingFaces = 3 });
        waiting.ReplacementLabel.Should().BeNull();
        waiting.Dice.Should().Equal(new DiceCardDie("?", false));
        waiting.Messages[0].Text.Should().Be("En attente du /random 3");
    }

    /// <summary>Juste après un jet, reroll et dé restent affichés, mais ne se cliquent pas encore.</summary>
    [Fact]
    public void Create_JusteApresUnJet_BloqueLesLancers()
    {
        var input = Idle with { Result = Result([1, 2, 3]), Replacement = new("parieur", "Parieur", 3), RerollsLeft = 1 };

        var card = DiceCardModel.Create(input with { IsCoolingDown = true });
        card.CanReroll.Should().BeFalse();
        card.RerollDisabledReason.Should().Be("Une seconde entre deux jets.");
        card.ReplacementLabel.Should().NotBeNull();
        card.CanReplace.Should().BeFalse();

        card = DiceCardModel.Create(input);
        card.CanReroll.Should().BeTrue();
        card.CanReplace.Should().BeTrue();
    }

    /// <summary>Le dé remplace tout : un seul dé, le nom du trait, et plus de reroll.</summary>
    [Fact]
    public void Create_ResultatRemplace()
    {
        var effects = AppliedTraitEffects.None with { MalusSuccesses = 2, MalusTraitNames = ["Serment"] };
        var card = DiceCardModel.Create(Idle with
        {
            Result = Result([1, 2, 7], effects: effects) with { Replacement = new("Parieur", 3, 2) },
        });

        card.Dice.Should().Equal(new DiceCardDie("2", true));
        card.Successes.Should().Be(new DiceCardText("2 réussites", TextTone.Success));
        card.TraitLine.Should().Be("Dé 3, à la place du jet raté");
        card.TraitNames.Should().Be("Parieur");
        card.RerollLabel.Should().Be("Le dé 3 est définitif");
        card.CanReroll.Should().BeFalse();
    }

    /// <summary>Vérifie que la baisse du palier au reroll est expliquée, seule ou avec d'autres traits.</summary>
    [Theory]
    [InlineData(0, "Palier -1 pour ce jet", "Vagabond")]
    [InlineData(2, "2 aux dés, +2 par les traits et objets, palier -1", "Pistolero, Vagabond")]
    public void Create_PalierBaisse_EstExplique(int bonus, string line, string names)
    {
        var effects = AppliedTraitEffects.None with
        {
            BonusSuccesses = bonus,
            BonusTraitNames = bonus > 0 ? ["Pistolero"] : [],
            PalierReduction = 1,
            PalierTraitNames = ["Vagabond"],
        };

        var card = DiceCardModel.Create(Idle with { Result = Result([7, 8, 1], effects: effects) });

        card.TraitLine.Should().Be(line);
        card.TraitNames.Should().Be(names);
    }

    /// <summary>Vérifie les noms des traits, sans répéter celui qui a joué deux fois.</summary>
    [Fact]
    public void Create_AvecTraits_ListeLeursNomsSansDoublon()
    {
        var effects = AppliedTraitEffects.None with
        {
            BonusSuccesses = 2,
            MalusSuccesses = 1,
            BonusTraitNames = ["Pistolero", "Coup critique"],
            MalusTraitNames = ["Polyviolence", "Pistolero"],
        };

        DiceCardModel.Create(Idle with { Result = Result([7, 8, 1], effects: effects) })
            .TraitNames.Should().Be("Pistolero, Coup critique, Polyviolence");
    }

    /// <summary>Vérifie la description du set écarté, choisi par le joueur ou imposé.</summary>
    [Theory]
    [InlineData(RollMode.Avantage, false, new[] { 2, 4, 6 }, "Avantage, set écarté : 2 · 4 · 6 (1 réussite)")]
    [InlineData(RollMode.Desavantage, false, new[] { 10, 9, 6 }, "Désavantage, set écarté : 0 · 9 · 6 (3 réussites)")]
    [InlineData(RollMode.Avantage, true, new[] { 2, 4, 1 }, "Avantage imposé, set écarté : 2 · 4 · 1 (aucune réussite)")]
    [InlineData(RollMode.Desavantage, true, new[] { 2, 4, 5 }, "Désavantage imposé, set écarté : 2 · 4 · 5 (1 réussite)")]
    public void Create_SetEcarte_EstDecrit(RollMode mode, bool forced, int[] rejected, string expected)
    {
        var effects = AppliedTraitEffects.None with { ForcedMode = forced ? mode : null };

        DiceCardModel.Create(Idle with { Result = Result([7, 8, 1], effects: effects, rejected: rejected, mode: mode) })
            .ModeLine.Should().Be(expected);
    }

    /// <summary>Vérifie que deux modes contraires sont expliqués, sinon le set unique surprendrait.</summary>
    [Fact]
    public void Create_ModesContraires_ExpliqueLAnnulation()
        => DiceCardModel.Create(Idle with { Result = Result([7, 8, 1]) with { ModesCancelled = true } })
            .ModeLine.Should().Be("Avantage et désavantage s'annulent.");

    /// <summary>Vérifie que changer de mode après un jet ne change pas le résultat affiché.</summary>
    [Fact]
    public void Create_ModeChangeApresLeJet_GardeLeModeDuJet()
    {
        var engine = StsEngine.CreateDefault();
        engine.Mode = RollMode.Avantage;
        engine.Roll();
        var before = DiceCardModel.Create(Idle with { Result = engine.LastResult });

        engine.Mode = RollMode.Desavantage;
        var after = DiceCardModel.Create(Idle with { Result = engine.LastResult });

        after.ModeLine.Should().StartWith("Avantage, set écarté").And.Be(before.ModeLine);
    }

    /// <summary>Vérifie le libellé du reroll dans tous les états.</summary>
    [Theory]
    [InlineData(EngineState.Idle)]
    [InlineData(EngineState.WaitingDice)]
    public void Create_Reroll_AfficheLeResteEtLeTotal(EngineState state)
        => DiceCardModel.Create(Idle with { State = state, RerollsLeft = 2 })
            .RerollLabel.Should().Be("Reroll des 3 dés (2 sur 3)");

    /// <summary>Vérifie que les rerolls liés à l'action sont annoncés à part, avec leur trait.</summary>
    [Fact]
    public void Create_RerollsDAction_AjoutesAuLibelle()
    {
        var input = Idle with { Result = Result([7, 8, 1]), RerollsLeft = 2, ActionRerolls = [new("Ul'dien", 1)] };

        DiceCardModel.Create(input).RerollLabel.Should().Be("Reroll des 3 dés (2 sur 3, +1 Ul'dien)");
        DiceCardModel.Create(input with { ActionRerolls = [new("Ul'dien", 1), new("Négociant", 2)] })
            .RerollLabel.Should().Be("Reroll des 3 dés (2 sur 3, +1 Ul'dien, +2 Négociant)");
    }

    /// <summary>Vérifie qu'un reroll d'action suffit quand il n'en reste plus d'autre.</summary>
    [Fact]
    public void Create_SeulementUnRerollDAction_PermetLeReroll()
    {
        var card = DiceCardModel.Create(Idle with
        {
            Result = Result([7, 8, 1]), RerollsLeft = 0, ActionRerolls = [new("Ul'dien", 1)],
        });

        card.CanReroll.Should().BeTrue();
        card.RerollDisabledReason.Should().BeNull();
    }

    /// <summary>Vérifie que le reroll est possible avec un résultat et un reroll restant.</summary>
    [Fact]
    public void Create_ResultatEtRerollRestant_PermetLeReroll()
    {
        var card = DiceCardModel.Create(Idle with { Result = Result([7, 8, 1]), RerollsLeft = 1 });

        card.CanReroll.Should().BeTrue();
        card.RerollDisabledReason.Should().BeNull();
    }

    /// <summary>Vérifie qu'un reroll sans réponse peut être relancé.</summary>
    [Fact]
    public void Create_RerollSansReponse_PermetDeRelancerLeReroll()
        => DiceCardModel.Create(Idle with { Result = Result([7, 8, 1]), HasNoResponse = true })
            .CanReroll.Should().BeTrue();

    /// <summary>Vérifie les cas où le reroll est impossible et leur raison.</summary>
    [Theory]
    [InlineData(EngineState.Idle, false, false, 3, null)]
    [InlineData(EngineState.Idle, true, false, 0, "Plus de rerolls pour cet event.")]
    [InlineData(EngineState.WaitingDice, true, false, 3, "En attente du /random.")]
    [InlineData(EngineState.Idle, true, true, 3, "Relancez d'abord l'action.")]
    public void Create_RerollImpossible_DonneLaRaison(
        EngineState state, bool hasResult, bool blocked, int left, string? reason)
    {
        var card = DiceCardModel.Create(Idle with
        {
            State = state,
            Result = hasResult ? Result([7, 8, 1]) : null,
            HasNoResponse = blocked,
            IsRerollBlocked = blocked,
            RerollsLeft = left,
        });

        card.CanReroll.Should().BeFalse();
        card.RerollDisabledReason.Should().Be(reason);
    }

    /// <summary>Vérifie le résumé du jet dans chaque état.</summary>
    [Fact]
    public void Summarize_ResumeChaqueEtat()
    {
        var withResult = Idle with { Result = Result([7, 8, 1]) };

        DiceCardModel.Summarize(Idle).Should().BeNull();
        DiceCardModel.Summarize(withResult).Should().Be(new DiceCardText("2 réussites", TextTone.Success));
        DiceCardModel.Summarize(withResult with { State = EngineState.WaitingDice })
            .Should().Be(new DiceCardText("En attente…", TextTone.Warning));
        DiceCardModel.Summarize(withResult with { HasNoResponse = true })
            .Should().Be(new DiceCardText("Pas de réponse", TextTone.Warning));
    }

    private static RollResult Result(
        int[] dice,
        int palier = 5,
        AppliedTraitEffects? effects = null,
        int[]? rejected = null,
        RollMode mode = RollMode.Normal,
        string? action = null)
        => new(
            new DiceSet(dice),
            rejected is null ? null : new DiceSet(rejected),
            dice.Count(value => value >= palier),
            palier,
            effects ?? AppliedTraitEffects.None,
            action is null ? null : new RollAction { Id = "action", Name = action },
            mode);
}
