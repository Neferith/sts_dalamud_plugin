namespace STSPlugin.Presentation;

/// <summary>Saisie d'une nouvelle certification.</summary>
public sealed class CertificationDraft
{
    /// <summary>Nom.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Trait d'origine débloqué, ou null.</summary>
    public string? OriginTraitId { get; set; }

    /// <summary>Compétence d'arme concernée, ou null.</summary>
    public string? WeaponAbilityId { get; set; }

    /// <summary>Points offerts si une arme est choisie.</summary>
    public int FreePoints { get; set; } = 1;

    /// <summary>Indique que la certification peut être ajoutée.</summary>
    public bool CanAdd => !string.IsNullOrWhiteSpace(Name);

    /// <summary>Points réellement offerts : aucun sans arme.</summary>
    public int GrantedPoints => WeaponAbilityId is null ? 0 : FreePoints;
}
