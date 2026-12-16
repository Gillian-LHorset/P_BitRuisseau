using BitRuisseau.Core.Models;

namespace BitRuisseau.Core.Services;

/// <summary>
/// Scanner de la bibliothèque locale : parcourt les dossiers de musique
/// répertoriés, lit les métadonnées de chaque fichier audio et renvoie la
/// liste triée alphabétiquement par titre (insensible à la casse, stable).
/// </summary>
public class MusicLibrary
{
    /// <summary>Extensions audio reconnues et affichées sur la page d'accueil.</summary>
    public static readonly IReadOnlyList<string> AudioExtensions =
        new[] { ".mp3", ".flac", ".ogg", ".oga", ".m4a", ".aac", ".wav", ".wma" };

    private readonly IMusicMetadataReader _metadataReader;

    public MusicLibrary(IMusicMetadataReader metadataReader)
    {
        _metadataReader = metadataReader;
    }

    /// <summary>
    /// Scanne tous les dossiers indiqués et renvoie les musiques triées par
    /// titre (insensible à la casse). L'ordre est stable : deux titres
    /// identiques conservent leur ordre de scan, départagés par chemin.
    /// </summary>
    public IReadOnlyList<MusicItem> Scan(IEnumerable<string> folders)
    {
        return SortByTitle(folders.SelectMany(EnumerateAudioFiles).Select(_metadataReader.Read));
    }

    /// <summary>Tri alphabétique par titre, insensible à la casse et stable.</summary>
    public static IReadOnlyList<MusicItem> SortByTitle(IEnumerable<MusicItem> musics)
    {
        // OrderBy de LINQ est documenté comme stable ; ThenBy rend l'ordre
        // déterministe quand deux fichiers portent le même titre.
        return musics
            .OrderBy(music => music.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(music => music.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Fichiers audio du dossier (niveau racine, sans récursion). Un dossier
    /// absent, vide ou inaccessible donne simplement une liste vide.
    /// </summary>
    private static IEnumerable<string> EnumerateAudioFiles(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            yield break;
        }

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        foreach (string file in files)
        {
            if (AudioExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
            {
                yield return file;
            }
        }
    }
}
