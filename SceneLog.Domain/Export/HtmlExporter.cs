using System.Net;
using System.Text;
using SceneLog.Domain.Cleaning;
using SceneLog.Domain.Models;

namespace SceneLog.Domain.Export;

/// <summary>
/// Exporteur HTML (lot 7.1) : fichier autonome, CSS intégré, clair et sombre
/// (prefers-color-scheme), lisible à l'impression. Aucun script, aucune ressource
/// externe. TOUT texte passe par <see cref="WebUtility.HtmlEncode"/>. Couleur des
/// noms selon l'ordre d'apparition, jamais selon GetHashCode.
/// </summary>
public sealed class HtmlExporter : ISceneExporter
{
    // CSS construit depuis la palette sombre PARTAGÉE (ExportNamePalette, lot 8.5) :
    // une seule définition des couleurs pour le CSS et l'aperçu. Seul --n6 change
    // de valeur (#ff9bce, avant identique à --n1) ; tout le reste est inchangé.
    private static readonly string Css = BuildCss();

    private static string BuildCss()
    {
        var darkVars = string.Join(";",
            ExportNamePalette.DarkRgb.Select((rgb, i) => $"--n{i}:#{rgb:x6}"));
        return
            ":root{--bg:#ffffff;--fg:#24292f;--muted:#57606a;--quote-bg:#f6f8fa;--n0:#0550ae;--n1:#8250df;--n2:#0a7d4f;--n3:#9a6700;--n4:#cf222e;--n5:#116329;--n6:#6639ba;--n7:#953800}\n" +
            "@media (prefers-color-scheme:dark){:root{--bg:#0d1117;--fg:#e6edf3;--muted:#8b949e;--quote-bg:#161b22;" +
            darkVars + "}}\n" +
            "body{background:var(--bg);color:var(--fg);font-family:Georgia,'Times New Roman',serif;max-width:52em;margin:2em auto;padding:0 1em;line-height:1.5}\n" +
            "h1{font-size:1.4em;margin-bottom:0.2em}\n" +
            ".meta,.participants{color:var(--muted);margin:0.2em 0}\n" +
            ".line{margin:0.7em 0}\n" +
            ".name{font-weight:bold}\n" +
            ".c0{color:var(--n0)}.c1{color:var(--n1)}.c2{color:var(--n2)}.c3{color:var(--n3)}.c4{color:var(--n4)}.c5{color:var(--n5)}.c6{color:var(--n6)}.c7{color:var(--n7)}\n" +
            ".time,.channel{color:var(--muted);font-size:0.85em;margin-right:0.4em}\n" +
            "blockquote.line{margin:0.7em 0;padding:0.2em 0.8em;border-left:3px solid var(--muted);background:var(--quote-bg)}\n" +
            ".place{text-align:center;color:var(--muted);margin:1em 0}\n" +
            "@media print{body{max-width:none;margin:0}blockquote.line{background:none}}";
    }

    private readonly ExportPreparer _preparer;

    /// <summary>Initialise l'exporteur.</summary>
    /// <param name="timeZone">Fuseau pour les dates et heures locales.</param>
    /// <param name="channelLabels">Libellés courts des canaux, propres à l'export.</param>
    public HtmlExporter(TimeZoneInfo timeZone, IReadOnlyDictionary<SceneChannel, string> channelLabels)
        => _preparer = new ExportPreparer(timeZone, channelLabels);

    /// <inheritdoc/>
    public string FileExtension => "html";

    /// <inheritdoc/>
    public string Export(Scene scene, CleanedScene cleaned, ExportOptions options)
        => ExportPrepared(_preparer.Prepare(scene, cleaned, options));

    /// <inheritdoc/>
    public string ExportPrepared(PreparedExport prepared)
    {
        // Couleur des noms selon l'ordre d'apparition (jamais GetHashCode) —
        // fonction PARTAGÉE avec l'aperçu HTML (lot 8.5).
        var colorIndex = ExportNameColors.ByAppearance(prepared.Lines);

        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html>\n<html lang=\"fr\">\n<head>\n<meta charset=\"utf-8\">\n<title>")
          .Append(Encode(prepared.Title))
          .Append("</title>\n<style>\n").Append(Css).Append("\n</style>\n</head>\n<body>\n");

        // En-tête déduit de Date (remplie seulement si l'en-tête est demandé).
        if (prepared.Date is not null)
        {
            if (!string.IsNullOrWhiteSpace(prepared.Title))
                sb.Append("<h1>").Append(Encode(prepared.Title)).Append("</h1>\n");
            sb.Append("<p class=\"meta\">").Append(Encode(prepared.Date));
            if (prepared.Place is not null)
                sb.Append(" — ").Append(Encode(prepared.Place));
            sb.Append("</p>\n");
            if (prepared.Participants.Count > 0)
            {
                sb.Append("<p class=\"participants\">Participants : ")
                  .Append(string.Join(", ", prepared.Participants.Select(Encode)))
                  .Append("</p>\n");
            }
        }

        foreach (var line in prepared.Lines)
            sb.Append(RenderLine(line, colorIndex)).Append('\n');

        sb.Append("</body>\n</html>");
        return sb.ToString();
    }

    private static string RenderLine(PreparedLine line, Dictionary<string, int> colorIndex)
    {
        var prefix = "";
        if (line.Time is not null)
            prefix += $"<span class=\"time\">[{line.Time}]</span> ";
        if (line.ChannelLabel is not null)
            prefix += $"<span class=\"channel\">[{Encode(line.ChannelLabel)}]</span> ";

        string NameSpan(string name)
            => $"<span class=\"name c{colorIndex[name] % 8}\">{Encode(name)}</span>";

        return line.Kind switch
        {
            PreparedLineKind.PlaceChange => $"<div class=\"place\">— {Encode(line.Text)} —</div>",
            PreparedLineKind.Speech => $"<div class=\"line\">{prefix}{NameSpan(line.DisplayName!)} : {Encode(line.Text)}</div>",
            PreparedLineKind.Emote => $"<div class=\"line\">{prefix}{NameSpan(line.DisplayName!)}{EmoteText(line.Text)}</div>",
            PreparedLineKind.StandardEmote => $"<div class=\"line\">{prefix}<em>{Encode(line.Text)}</em></div>",
            PreparedLineKind.Roll => $"<blockquote class=\"line\">{prefix}{NameSpan(line.DisplayName!)} — {Encode(line.Text)}</blockquote>",
            PreparedLineKind.Random => $"<blockquote class=\"line\">{prefix}{Encode(line.Text)}</blockquote>",
            PreparedLineKind.Plain => $"<div class=\"line\">{prefix}{Encode(line.Text)}</div>",
            _ => $"<div class=\"line\">{prefix}{Encode(line.Text)}</div>",
        };
    }

    // L'espace garantie vient de la règle partagée LineTextPreparer.EmoteText ;
    // l'encodage reste propre au HTML (chaque format échappe à sa façon).
    private static string EmoteText(string text)
        => text.StartsWith(' ') ? Encode(text) : " " + Encode(text);

    private static string Encode(string text) => WebUtility.HtmlEncode(text);
}
