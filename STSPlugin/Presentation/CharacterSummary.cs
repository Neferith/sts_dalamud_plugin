namespace STSPlugin.Presentation;

/// <summary>Résume un personnage sur une ligne.</summary>
public static class CharacterSummary
{
    /// <summary>Écrit le rang et le job d'un personnage.</summary>
    /// <param name="rankLabel">Nom du rang.</param>
    /// <param name="jobName">Nom du job, ou null si aucun.</param>
    /// <returns>« Vétéran, Machiniste » ou « Vétéran, sans job ».</returns>
    public static string RankAndJob(string rankLabel, string? jobName) => $"{rankLabel}, {jobName ?? "sans job"}";
}
