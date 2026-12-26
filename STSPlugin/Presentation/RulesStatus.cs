using Sts.Domain.DataSource;

namespace STSPlugin.Presentation;

/// <summary>Décrit d'où viennent les règles chargées.</summary>
public static class RulesStatus
{
    /// <summary>Décrit la provenance des règles.</summary>
    /// <param name="usesSite">Vrai si le joueur a choisi le site de la guilde.</param>
    /// <param name="origin">Provenance réelle, ou null si elle est inconnue.</param>
    /// <returns>Le texte et son rôle de couleur.</returns>
    public static (string Text, TextTone Tone) Describe(bool usesSite, DataOrigin? origin)
    {
        if (!usesSite)
            return ("Règles livrées avec le plugin", TextTone.Muted);

        return origin switch
        {
            DataOrigin.Remote => ("Règles du site", TextTone.Success),
            DataOrigin.DiskCache => ("Site injoignable : dernière copie", TextTone.Warning),
            DataOrigin.Bundled => ("Site injoignable : règles livrées avec le plugin", TextTone.Warning),
            _ => ("Règles non chargées", TextTone.Muted),
        };
    }
}
