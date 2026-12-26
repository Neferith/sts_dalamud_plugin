using System;
using System.Text;

namespace STSPlugin.Presentation;

/// <summary>Taille des champs de texte, qu'ImGui compte en octets UTF-8.</summary>
public static class TextCapacity
{
    /// <summary>Calcule la taille d'un champ sans jamais couper le texte qu'il contient déjà.</summary>
    /// <param name="value">Texte actuel, peut-être écrit sur le site, sans limite.</param>
    /// <param name="maxLength">Taille maximale d'une nouvelle saisie.</param>
    /// <returns>La taille à donner au champ.</returns>
    public static int For(string value, int maxLength) => Math.Max(maxLength, Encoding.UTF8.GetByteCount(value));
}
