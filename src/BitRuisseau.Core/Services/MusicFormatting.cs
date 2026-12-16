using System.Globalization;

namespace BitRuisseau.Core.Services;

/// <summary>
/// Formatage lisible des durées et des tailles de fichiers pour l'affichage.
/// Culture invariante : le séparateur décimal reste « . » quel que soit l'OS.
/// </summary>
public static class MusicFormatting
{
    private const double BytesPerKiB = 1024;
    private const double BytesPerMiB = 1024 * 1024;
    private const double BytesPerGiB = 1024 * 1024 * 1024;

    /// <summary>Met en forme une durée : « 3:45 » en dessous d'une heure, « 1:02:03 » au-delà.</summary>
    public static string Duration(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            return string.Empty;
        }

        int totalSeconds = (int)Math.Round(duration.TotalSeconds);
        return totalSeconds >= 3600
            ? string.Create(CultureInfo.InvariantCulture, $"{totalSeconds / 3600}:{totalSeconds % 3600 / 60:D2}:{totalSeconds % 60:D2}")
            : string.Create(CultureInfo.InvariantCulture, $"{totalSeconds / 60}:{totalSeconds % 60:D2}");
    }

    /// <summary>Met en forme une taille en octets en unités lisibles (« 4.2 Mo »).</summary>
    public static string Size(long sizeBytes)
    {
        return sizeBytes switch
        {
            < 1024 => $"{sizeBytes} o",
            < 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{sizeBytes / BytesPerKiB:0} Ko"),
            < 1024L * 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{sizeBytes / BytesPerMiB:0.0} Mo"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{sizeBytes / BytesPerGiB:0.00} Go")
        };
    }
}
