using BitRuisseau.Models;

namespace BitRuisseau.Services;

/// <summary>
/// Gestion en mémoire des dossiers de musique. Les données ci-dessous sont
/// des données de test : la sélection réelle des dossiers et la persistance
/// seront implémentées dans l'US « Ajout de musique ».
/// </summary>
public class MusicLibraryService : IMusicLibraryService
{
    private readonly List<MusicFolder> _folders = new();

    public MusicLibraryService()
    {
        // Données de test, à remplacer par la réelle gestion des dossiers (US « Ajout de musique »).
        _folders.Add(new MusicFolder(@"C:\Musique"));
        _folders.Add(new MusicFolder(@"C:\Musique\Rock"));
        _folders.Add(new MusicFolder(@"C:\Musique\Jazz"));
    }

    public IReadOnlyList<MusicFolder> Folders => _folders;

    public void AddFolder(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return;
        }

        if (_folders.Any(f => string.Equals(f.FullPath, fullPath, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        _folders.Add(new MusicFolder(fullPath));
    }

    public void RemoveFolder(MusicFolder folder)
    {
        _folders.Remove(folder);
    }
}
