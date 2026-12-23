using BitRuisseau.Core.Services;

namespace BitRuisseau.Core.Models;

/// <summary>
/// Une musique affichée sur la page d'accueil : métadonnées lues dans les
/// tags du fichier (ID3, Vorbis, ...) et informations disque (taille).
/// Les champs absents des tags restent vides (jamais null) pour l'affichage.
/// </summary>
public class MusicItem
{
    public required string Title { get; init; }

    public string Artist { get; init; } = string.Empty;

    public string Album { get; init; } = string.Empty;

    public string Year { get; init; } = string.Empty;

    /// <summary>Durée du morceau ; zéro si inconnue (fichier illisible).</summary>
    public TimeSpan Duration { get; init; }

    /// <summary>Taille du fichier en octets.</summary>
    public long SizeBytes { get; init; }

    /// <summary>Chemin complet du fichier, pour les évolutions (lecture P2P, etc.).</summary>
    public required string FilePath { get; init; }

    /// <summary>Durée lisible (« 3:45 », « 1:02:03 ») ; vide si inconnue.</summary>
    public string DurationText => MusicFormatting.Duration(Duration);

    /// <summary>Taille lisible (« 4.2 Mo »).</summary>
    public string SizeText => MusicFormatting.Size(SizeBytes);
}
