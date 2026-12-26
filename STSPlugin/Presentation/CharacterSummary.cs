namespace STSPlugin.Presentation;

/// <summary>Résume un personnage sur une ligne.</summary>
public static class CharacterSummary
{
    /// <summary>Écrit le rang ou la race d'un personnage, puis son job.</summary>
    /// <param name="label">Nom du rang ou de la race.</param>
    /// <param name="jobName">Nom du job, ou null si aucun.</param>
    /// <returns>« Vétéran, Machiniste » ou « Vétéran, sans job ».</returns>
    public static string WithJob(string label, string? jobName) => $"{label}, {jobName ?? "sans job"}";
}
