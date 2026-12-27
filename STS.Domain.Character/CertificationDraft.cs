namespace Sts.Domain.Character;

/// <summary>Ce que donne une certification.</summary>
public enum CertificationKind
{
    /// <summary>Un trait d'origine.</summary>
    Origin,

    /// <summary>Un sujet de connaissance.</summary>
    Knowledge,

    /// <summary>Des points sur une arme.</summary>
    Weapon,
}

/// <summary>Trait ou arme que peut donner une certification.</summary>
/// <param name="Id">Identifiant.</param>
/// <param name="Name">Nom.</param>
public sealed record CertificationTarget(string Id, string Name);

/// <summary>Saisie d'une nouvelle certification. Plugin, site et admin suivent les mêmes règles.</summary>
public sealed class CertificationDraft
{
    /// <summary>Ce que donne la certification. Les choix des autres genres sont ignorés.</summary>
    public CertificationKind Kind { get; set; }

    /// <summary>Nom saisi, pour une origine ou une arme. Vide, il devient celui du trait ou de l'arme.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Trait d'origine choisi, ou null.</summary>
    public CertificationTarget? Origin { get; set; }

    /// <summary>Sujet de connaissance choisi, ou null.</summary>
    public CertificationTarget? Topic { get; set; }

    /// <summary>Sous-sujet auquel la connaissance se limite, ou vide.</summary>
    public string Detail { get; set; } = string.Empty;

    /// <summary>Compétence d'arme choisie, ou null.</summary>
    public CertificationTarget? Weapon { get; set; }

    /// <summary>Points offerts si une arme est choisie.</summary>
    public int FreePoints { get; set; } = 1;

    /// <summary>Indique que la certification peut être ajoutée.</summary>
    public bool CanAdd => FinalName.Length > 0;

    /// <summary>Raison à afficher quand rien ne peut être ajouté.</summary>
    public string MissingReason
        => Kind == CertificationKind.Knowledge ? "Choisissez un sujet." : "Donnez un nom à la certification.";

    private string FinalName => Kind switch
    {
        CertificationKind.Knowledge => Topic is null ? string.Empty : Certification.KnowledgeName(Topic.Name, Detail),
        _ when !string.IsNullOrWhiteSpace(Name) => Name.Trim(),
        CertificationKind.Weapon => Weapon?.Name ?? string.Empty,
        _ => Origin?.Name ?? string.Empty,
    };

    /// <summary>Crée la certification saisie.</summary>
    /// <returns>Une nouvelle certification.</returns>
    public Certification Create()
    {
        var weaponId = Kind == CertificationKind.Weapon ? Weapon?.Id : null;
        return new Certification
        {
            Name = FinalName,
            LinkedOriginTraitId = Kind switch
            {
                CertificationKind.Origin => Origin?.Id,
                CertificationKind.Knowledge => Topic?.Id,
                _ => null,
            },
            LinkedAbilityId = weaponId,
            FreePoints = weaponId is null ? 0 : FreePoints,
        };
    }
}
