using System.Text;

namespace BitRuisseau.Tests;

/// <summary>Dossier temporaire auto-nettoyé, pour les fixtures de tests.</summary>
public sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        FullPath = Path.Combine(Path.GetTempPath(), "bitruisseau-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(FullPath);
    }

    /// <summary>Chemin complet du dossier temporaire.</summary>
    public string FullPath { get; }

    /// <summary>Crée un sous-dossier et renvoie son chemin complet.</summary>
    public string CreateSubDirectory(string name)
    {
        string path = Path.Combine(FullPath, name);
        Directory.CreateDirectory(path);
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(FullPath, recursive: true);
        }
        catch (IOException)
        {
            // Nettoyage de son mieux : un fichier verrouillé ne doit pas faire échouer le test.
        }
    }
}
