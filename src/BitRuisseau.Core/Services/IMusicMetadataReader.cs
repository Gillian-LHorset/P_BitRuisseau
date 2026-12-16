using BitRuisseau.Core.Models;

namespace BitRuisseau.Core.Services;

/// <summary>Abstraction de la lecture des métadonnées d'un fichier audio.</summary>
public interface IMusicMetadataReader
{
    /// <summary>
    /// Lit les métadonnées du fichier indiqué. Ne doit jamais lever :
    /// un fichier illisible produit une entrée dégradée (titre = nom du fichier).
    /// </summary>
    MusicItem Read(string filePath);
}
