using System.Text.Json;
using BitRuisseau.Core.Models;

namespace BitRuisseau.Core;

/// <summary>
/// Dépôt des dossiers de musique répertoriés : liste en mémoire, persistance
/// JSON locale (dossier de données de l'application) et purge silencieuse
/// des chemins qui n'existent plus sur le disque au chargement.
/// </summary>
public class FolderRepository
{
    /// <summary>Nom du fichier de persistance, dans le dossier de données du dépôt.</summary>
    public const string StoreFileName = "folders.json";

    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    private readonly string _storeFilePath;
    private readonly List<MusicFolder> _folders = new();

    /// <summary>Crée le dépôt avec le dossier de données par défaut (%APPDATA%/BitRuisseau).</summary>
    public FolderRepository()
        : this(GetDefaultStoreDirectory())
    {
    }

    /// <summary>Crée le dépôt en persistant dans le dossier indiqué (permet les tests).</summary>
    public FolderRepository(string storeDirectory)
    {
        _storeFilePath = Path.Combine(storeDirectory, StoreFileName);
    }

    /// <summary>Dossiers actuellement répertoriés.</summary>
    public IReadOnlyList<MusicFolder> Folders => _folders;

    /// <summary>
    /// Charge les dossiers depuis la persistance. Les chemins qui n'existent
    /// plus sur le disque sont retirés de la liste et de la persistance,
    /// silencieusement.
    /// </summary>
    public void Load()
    {
        _folders.Clear();

        if (!File.Exists(_storeFilePath))
        {
            return;
        }

        List<string>? storedPaths;
        try
        {
            storedPaths = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(_storeFilePath));
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            // Fichier absent, corrompu ou inaccessible : on repart d'une liste vide.
            return;
        }

        if (storedPaths is null)
        {
            return;
        }

        foreach (string path in storedPaths)
        {
            if (Directory.Exists(path))
            {
                _folders.Add(new MusicFolder(path));
            }
        }

        if (_folders.Count != storedPaths.Count)
        {
            // Nettoyage silencieux : la persistance ne garde que les dossiers existants.
            Save();
        }
    }

    /// <summary>
    /// Répertorie un dossier de musique et le persiste. Sans effet (et faux)
    /// si le chemin est vide ou déjà répertorié.
    /// </summary>
    public bool Add(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return false;
        }

        if (_folders.Any(folder => string.Equals(folder.FullPath, fullPath, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        _folders.Add(new MusicFolder(fullPath));
        Save();
        return true;
    }

    /// <summary>Retire un dossier de la liste répertoriée et persiste.</summary>
    public bool Remove(MusicFolder folder)
    {
        MusicFolder? listed = _folders.FirstOrDefault(f =>
            string.Equals(f.FullPath, folder.FullPath, StringComparison.OrdinalIgnoreCase));
        if (listed is null)
        {
            return false;
        }

        _folders.Remove(listed);
        Save();
        return true;
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_storeFilePath)!);
            List<string> paths = _folders.Select(folder => folder.FullPath).ToList();
            File.WriteAllText(_storeFilePath, JsonSerializer.Serialize(paths, SerializerOptions));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // La persistance est de son mieux : en cas d'échec d'écriture (disque,
            // droits), la liste en mémoire reste correcte pour la session en cours.
        }
    }

    private static string GetDefaultStoreDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BitRuisseau");
}
