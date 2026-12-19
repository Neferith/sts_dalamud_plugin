namespace Sts.Domain.DataSource;

/// <summary>
/// Contrat pour les modèles de données ayant un identifiant.
/// </summary>
public interface IHasId
{
    /// <summary>Identifiant unique de l'élément.</summary>
    string Id { get; set; }
}
