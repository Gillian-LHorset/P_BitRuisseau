using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

/// <summary>
/// Surveillance du disque : une musique supprimée (ou ajoutée) dans un
/// dossier répertorié déclenche LibraryChanged, avec regroupement des
/// rafales d'événements Windows. Tests asynchrones bornés dans le temps.
/// </summary>
public class LibraryWatcherTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    [Fact]
    public async Task SuppressionDUnFichier_DetecteEtSignalee()
    {
        string path = TestAudioFactory.CreateMp3(_temp.FullPath, "a-supprimer.mp3", title: "A supprimer");
        var watcher = new LibraryWatcher(new[] { _temp.FullPath });
        try
        {
            var signaled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            watcher.LibraryChanged += (_, _) => signaled.TrySetResult(true);

            File.Delete(path); // équivalent d'une suppression via l'explorateur Windows

            Task completed = await Task.WhenAny(signaled.Task, Task.Delay(5000));
            Assert.Same(signaled.Task, completed);
        }
        finally
        {
            watcher.Dispose();
        }
    }

    [Fact]
    public async Task AjoutDUnFichier_DetecteEtSignalee()
    {
        var watcher = new LibraryWatcher(new[] { _temp.FullPath });
        try
        {
            var signaled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            watcher.LibraryChanged += (_, _) => signaled.TrySetResult(true);

            TestAudioFactory.CreateMp3(_temp.FullPath, "ajoutee.mp3", title: "Ajoutee");

            Task completed = await Task.WhenAny(signaled.Task, Task.Delay(5000));
            Assert.Same(signaled.Task, completed);
        }
        finally
        {
            watcher.Dispose();
        }
    }

    [Fact]
    public async Task SuppressionDansUnSousDossier_DetecteEtSignalee()
    {
        string subFolder = _temp.CreateSubDirectory("sous-dossier");
        string path = TestAudioFactory.CreateMp3(subFolder, "profonde.mp3", title: "Profonde");
        var watcher = new LibraryWatcher(new[] { _temp.FullPath });
        try
        {
            var signaled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            watcher.LibraryChanged += (_, _) => signaled.TrySetResult(true);

            File.Delete(path);

            Task completed = await Task.WhenAny(signaled.Task, Task.Delay(5000));
            Assert.Same(signaled.Task, completed);
        }
        finally
        {
            watcher.Dispose();
        }
    }

    [Fact]
    public void DossierInexistant_AccepteSansErreur_EtNeSurveilleRien()
    {
        var watcher = new LibraryWatcher(new[] { Path.Combine(_temp.FullPath, "inexistant") });
        watcher.Dispose(); // ne doit pas lever
    }

    [Fact]
    public void UpdateFolders_RemplaceLesDossiersSurveilles()
    {
        var watcher = new LibraryWatcher(new[] { _temp.FullPath });
        try
        {
            string other = _temp.CreateSubDirectory("autre");
            watcher.UpdateFolders(new[] { other }); // ne doit pas lever
        }
        finally
        {
            watcher.Dispose();
        }
    }

    public void Dispose() => _temp.Dispose();
}
