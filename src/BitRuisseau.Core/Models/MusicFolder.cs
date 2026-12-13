using System.IO;

namespace BitRuisseau.Core.Models;

/// <summary>
/// Dossier de musique répertorié dans la bibliothèque.
/// </summary>
public class MusicFolder
{
    public MusicFolder(string fullPath)
    {
        FullPath = fullPath;
    }

    /// <summary>Chemin complet du dossier sur le disque.</summary>
    public string FullPath { get; }

    /// <summary>Nom du dossier (dernier segment du chemin), pour l'affichage compact.</summary>
    public string Name
    {
        get
        {
            string trimmed = FullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string name = Path.GetFileName(trimmed);
            return string.IsNullOrEmpty(name) ? FullPath : name;
        }
    }
}
