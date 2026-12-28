using FluentAssertions;
using Sts.Domain;
using Sts.Domain.Character;
using STSPlugin.Presentation;
using Xunit;

namespace STSPlugin.Tests.Presentation;

/// <summary>Fige le texte de la fiche copiée pour Discord.</summary>
public sealed class DiscordSheetFormatterTests
{
    /// <summary>Fiche vide.</summary>
    [Fact]
    public void Format_FicheVide()
        => Format(new Character { Name = "Aldric" }).Should().Be("""
            ```
            Hyur - Sans classe
            ```

            ```
            **Rang :** Novice
            **Réussite :** 7+
            **Rerolls :** 1
            **Réputation :** Inexistant (+0)
            **Avoirs de compagnie :** 0

            **Histoire :** ...
            ```

            ## Capacités :
            - Aucune

            ## Passifs :
            - Aucun

            ## Connaissances :
            - Aucune

            ## Traits :
            - Aucun

            ## Certifications :
            - Aucune

            ## Inventaire :
            - Aucun objet.
            """.ReplaceLineEndings("\n"));

    /// <summary>Fiche complète.</summary>
    [Fact]
    public void Format_FicheComplete()
    {
        var character = new Character
        {
            Name = "Aldric",
            Race = CharacterRace.Miqote,
            JobId = "machiniste",
            RankKey = RankKey.Veteran,
            ReputationLevel = -2,
            Histoire = " Ancien armurier. ",
            Credits = 7,
            OriginTraitId = "garlemaldais",
            EquippedTraitIds = ["pistolero", "disparu"],
            EquippedAbilities =
            [
                new EquippedAbility { AbilityId = "arme_a_feu", Level = 2 },
                new EquippedAbility { AbilityId = "souffle", Level = 1 },
            ],
            Certifications =
            [
                new Certification { Name = "Enfant de Garlemald", LinkedOriginTraitId = "garlemaldais" },
                new Certification { Name = "Histoire (Eorzea)", LinkedOriginTraitId = "savoir_histoire" },
                new Certification { Name = "Tireur", LinkedAbilityId = "arme_a_feu", FreePoints = 1 },
                new Certification { Name = "Histoire (Ilsabard)", LinkedOriginTraitId = "savoir_histoire" },
            ],
            Inventory =
            [
                new CharacterItem { Id = "fusil", Name = "Fusil", Category = ItemCategory.Weapon, LinkedAbilityId = "arme_a_feu", Description = "Canon rayé." },
                new CharacterItem { Id = "dague", Name = "Dague", Category = ItemCategory.Weapon, LinkedAbilityId = "bouclier", SortIndex = 1 },
                new CharacterItem { Id = "trousse", Name = "Trousse", Quantity = 2, Description = "Incomplète." },
                new CharacterItem { Id = "trefle", Name = "Trèfle", SortIndex = 1, Effects = [new() { Type = "Rerolls", Value = 1 }] },
            ],
            MainHandItemId = "fusil",
        };

        Format(character).Should().Be("""
            ```
            Miqo'te - Machiniste
            ```

            ```
            **Rang :** Vétéran
            **Réussite :** 5+
            **Rerolls :** 2
            **Réputation :** Hostile (-2)
            **Avoirs de compagnie :** 7

            **Histoire :** Ancien armurier.
            ```

            ## Capacités :
            - **Arme à feu Lv2** *(★ Tireur — 1 pt(s) gratuit(s))* :
            > Rang 1 : Tire.
            > Rang 2 : Tire bien.
            - **Second Souffle Lv1** :
            > ⏱ 1× par combat
            > Rang 1 : Dissipe une blessure.

            ## Passifs :
            - **Garlemaldais** *(★ Enfant de Garlemald — gratuit)* :
            > Reroll sur le magitek.

            ## Connaissances :
            - Histoire (Eorzea), Histoire (Ilsabard)

            ## Traits :
            - **Pistolero** :
            > +1 réussite.
            - **disparu**

            ## Certifications :
            - **Enfant de Garlemald**
            > Trait d'origine gratuit : Garlemaldais
            - **Tireur**
            > 1 pt(s) gratuit(s) sur : Arme à feu

            ## Inventaire :
            **Armes :**
            - **Fusil** *(équipée — main principale)* — compétence : Arme à feu
            > Canon rayé.
            - **Dague** *(non maîtrisée — palier 8)* — compétence : Coup de bouclier

            **Objets :**
            - **Trousse ×2**
            > Incomplète.
            - **Trèfle** — 1 reroll par event : Tous les jets
            """.ReplaceLineEndings("\n"));
    }

    /// <summary>Deux certifications sur le même élément ne font pas échouer la copie.</summary>
    [Fact]
    public void Format_CertificationsEnDouble_GardeLaPremiere()
    {
        var character = new Character
        {
            OriginTraitId = "garlemaldais",
            EquippedAbilities = [new EquippedAbility { AbilityId = "arme_a_feu", Level = 1 }],
            Certifications =
            [
                new Certification { Name = "Première", LinkedAbilityId = "arme_a_feu", FreePoints = 1, LinkedOriginTraitId = "garlemaldais" },
                new Certification { Name = "Seconde", LinkedAbilityId = "arme_a_feu", FreePoints = 2, LinkedOriginTraitId = "garlemaldais" },
            ],
        };

        Format(character).Should()
            .Contain("- **Arme à feu Lv1** *(★ Première — 1 pt(s) gratuit(s))* :")
            .And.Contain("- **Garlemaldais** *(★ Première — gratuit)* :")
            .And.Contain("- **Seconde**");
    }

    private static string Format(Character character)
        => DiscordSheetFormatter.Format(character, SheetFakes.Jobs, SheetFakes.Traits, SheetFakes.Abilities, SheetFakes.Actions)
            .ReplaceLineEndings("\n");
}
