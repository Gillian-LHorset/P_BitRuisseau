using System.Globalization;
using BitRuisseau.Core.Models;
using TagLib;

namespace BitRuisseau.Core.Services;

/// <summary>
/// Lecture des métadonnées via TagLib#, qui couvre les tags ID3 (MP3) et
/// Vorbis (FLAC/OGG) entre autres. Un fichier corrompu, non supporté ou
/// inaccessible produit une entrée dégradée plutôt qu'un crash : la page
/// d'accueil doit toujours pouvoir afficher la liste.
/// </summary>
public class TagLibMetadataReader : IMusicMetadataReader
{
    public MusicItem Read(string filePath)
    {
        long sizeBytes = GetSizeBytes(filePath);

        try
        {
            using TagLib.File file = TagLib.File.Create(filePath);
            string? title = file.Tag.Title;
            string? artist = FirstNonEmpty(file.Tag.FirstPerformer, file.Tag.FirstAlbumArtist);
            string? album = file.Tag.Album;
            uint year = file.Tag.Year;

            // Absence de titre dans les tags : on retombe sur le nom du fichier,
            // pour que la ligne reste identifiable à l'écran.
            return new MusicItem
            {
                Title = string.IsNullOrWhiteSpace(title)
                    ? Path.GetFileNameWithoutExtension(filePath)
                    : title,
                Artist = artist ?? string.Empty,
                Album = album ?? string.Empty,
                Year = year > 0 ? year.ToString(CultureInfo.InvariantCulture) : string.Empty,
                Duration = file.Properties?.Duration ?? TimeSpan.Zero,
                SizeBytes = sizeBytes,
                FilePath = filePath
            };
        }
        catch (Exception exception)
            when (exception is CorruptFileException or UnsupportedFormatException
                       or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new MusicItem
            {
                Title = Path.GetFileNameWithoutExtension(filePath),
                SizeBytes = sizeBytes,
                FilePath = filePath
            };
        }
    }

    private static long GetSizeBytes(string filePath)
    {
        try
        {
            return new FileInfo(filePath).Length;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
}
