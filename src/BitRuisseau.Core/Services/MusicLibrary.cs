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
    /// Scanne tous les dossiers indiqués (sous-dossiers inclus) et renvoie
    /// les musiques triées par titre (insensible à la casse). L'ordre est
    /// stable : deux titres identiques conservent leur ordre de scan,
    /// départagés par chemin. Un fichier présent dans plusieurs dossiers
    /// répertoriés (dossier parent + sous-dossier) n'est compté qu'une fois.
    /// </summary>
    public IReadOnlyList<MusicItem> Scan(IEnumerable<string> folders)
    {
        return SortByTitle(folders
            .SelectMany(EnumerateAudioFiles)
            // Déduplication par chemin : un dossier et son sous-dossier peuvent
            // être répertoriés en même temps, la même musique ne doit pas
            // apparaître deux fois sur la page d'accueil.
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(_metadataReader.Read));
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
    /// Fichiers audio du dossier, y compris dans ses sous-dossiers (parcours
    /// récursif). Un dossier absent, vide ou inaccessible donne simplement
    /// une liste vide ; les sous-dossiers inaccessibles sont ignorés.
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
            // IgnoreInaccessible : un sous-dossier sans permission n'interrompt pas le scan.
            files = Directory.EnumerateFiles(folder, "*", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true
            });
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
