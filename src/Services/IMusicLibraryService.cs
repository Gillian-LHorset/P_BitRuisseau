using BitRuisseau.Models;

namespace BitRuisseau.Services;

/// <summary>
/// Gère les dossiers de musique répertoriés dans l'application.
/// Sera étendu (persistance, scan des fichiers) avec l'US « Ajout de musique ».
/// </summary>
public interface IMusicLibraryService
{
    /// <summary>Dossiers actuellement répertoriés.</summary>
    IReadOnlyList<MusicFolder> Folders { get; }

    /// <summary>Répertorie un nouveau dossier de musique.</summary>
    void AddFolder(string fullPath);

    /// <summary>Retire un dossier de la liste répertoriée.</summary>
    void RemoveFolder(MusicFolder folder);
}
