using System.IO;

namespace BitRuisseau.Core.Services;

/// <summary>
/// Surveillance des dossiers de musique répertoriés : signale les changements
/// du disque (ajout, suppression, renommage de fichiers, sous-dossiers
/// inclus) avec anti-rebond, pour que la page d'accueil reflète l'état réel
/// des dossiers sans bouton « rafraîchir ». L'abonné reçoit l'événement sur
/// un thread d'arrière-plan : il doit le re-marshaller vers l'interface.
/// </summary>
public class LibraryWatcher : IDisposable
{
    /// <summary>Délai de calme avant de signaler, pour regrouper les rafales d'événements.</summary>
    public const int DebounceMilliseconds = 400;

    private readonly System.Threading.Timer _debounceTimer;
    private readonly object _lock = new();
    private readonly List<FileSystemWatcher> _watchers = new();

    /// <summary>Levé une fois que le disque est resté stable après un changement.</summary>
    public event EventHandler? LibraryChanged;

    public LibraryWatcher(IEnumerable<string> folders)
    {
        // Le minuteur ne répète pas : il est réarmé à chaque changement détecté.
        _debounceTimer = new System.Threading.Timer(_ => RaiseLibraryChanged(), null,
            Timeout.Infinite, Timeout.Infinite);
        UpdateFolders(folders);
    }

    /// <summary>
    /// Remplace les dossiers surveillés (appelé quand la liste répertoriée
    /// change). Lève LibraryChanged une fois si les dossiers ont changé.
    /// </summary>
    public void UpdateFolders(IEnumerable<string> folders)
    {
        lock (_lock)
        {
            foreach (FileSystemWatcher watcher in _watchers)
            {
                watcher.Dispose();
            }
            _watchers.Clear();

            foreach (string folder in folders)
            {
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                {
                    continue;
                }

                var watcher = new FileSystemWatcher(folder, "*")
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
                    EnableRaisingEvents = true
                };
                watcher.Created += (_, _) => ScheduleChange();
                watcher.Deleted += (_, _) => ScheduleChange();
                watcher.Renamed += (_, _) => ScheduleChange();
                watcher.Changed += (_, _) => ScheduleChange();
                watcher.Error += (_, _) => ScheduleChange();
                _watchers.Add(watcher);
            }
        }
    }

    private void ScheduleChange()
    {
        // Regroupe les rafales (une suppression Windows en génère plusieurs).
        _debounceTimer.Change(DebounceMilliseconds, Timeout.Infinite);
    }

    private void RaiseLibraryChanged()
    {
        LibraryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _debounceTimer.Dispose();
        lock (_lock)
        {
            foreach (FileSystemWatcher watcher in _watchers)
            {
                watcher.Dispose();
            }
            _watchers.Clear();
        }
    }
}
