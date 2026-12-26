using System.Collections.Generic;
using System.Linq;

namespace STSPlugin.Presentation;

/// <summary>Canal de chat proposé pour annoncer un résultat.</summary>
/// <param name="Label">Nom affiché.</param>
/// <param name="Command">Commande sans barre oblique, vide pour le canal en cours.</param>
public sealed record ChatChannel(string Label, string Command)
{
    /// <summary>Commande telle qu'elle se tape dans le jeu, ou un texte vide.</summary>
    public string Hint => Command.Length == 0 ? string.Empty : "/" + Command;
}

/// <summary>Canaux de chat connus.</summary>
public static class ChatChannels
{
    /// <summary>Canaux proposés, dans l'ordre d'affichage.</summary>
    public static IReadOnlyList<ChatChannel> All { get; } =
    [
        new("Canal en cours", ""),
        new("Dire", "say"),
        new("Équipe", "party"),
        new("Alliance", "alliance"),
        new("Linkshell 1", "ls1"),
        new("Linkshell 2", "ls2"),
        new("Linkshell 3", "ls3"),
        new("Linkshell 4", "ls4"),
        new("Linkshell 5", "ls5"),
        new("Linkshell 6", "ls6"),
        new("Linkshell 7", "ls7"),
        new("Linkshell 8", "ls8"),
        new("Linkshell inter-monde 1", "cwls1"),
        new("Linkshell inter-monde 2", "cwls2"),
        new("Linkshell inter-monde 3", "cwls3"),
        new("Linkshell inter-monde 4", "cwls4"),
    ];

    /// <summary>Retrouve un canal d'après sa commande enregistrée.</summary>
    /// <param name="command">Commande enregistrée.</param>
    /// <returns>Le canal, ou un canal nommé d'après la commande si elle n'est pas proposée.</returns>
    public static ChatChannel Find(string command)
        => All.FirstOrDefault(channel => channel.Command == command)
            ?? new ChatChannel("/" + command, command);
}
