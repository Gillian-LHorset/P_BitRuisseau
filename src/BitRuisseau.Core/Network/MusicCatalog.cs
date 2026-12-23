using BitRuisseau.Core.Models;
using BitRuisseau.Core.Services;

namespace BitRuisseau.Core.Network;

/// <summary>
/// Catalogue local des musiques partageables, indexé par empreinte BLAKE3.
/// Les refreshs sont sérialisés et les lectures renvoient des instantanés.
/// </summary>
public sealed class MusicCatalog
{
    private readonly MusicLibrary _library;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly object _sync = new();
    private IReadOnlyList<MusicCatalogEntry> _entries = Array.Empty<MusicCatalogEntry>();

    public MusicCatalog(MusicLibrary library)
    {
        _library = library ?? throw new ArgumentNullException(nameof(library));
    }

    public IReadOnlyList<MusicCatalogEntry> Entries
    {
        get
        {
            lock (_sync)
            {
                return _entries.ToArray();
            }
        }
    }

    /// <summary>Reconstruit le catalogue à partir des dossiers indiqués.</summary>
    public async Task RefreshAsync(IEnumerable<string> folders, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folders);
        string[] folderArray = folders.ToArray();

        await _refreshGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            IReadOnlyList<MusicItem> music = await Task.Run(
                () => _library.Scan(folderArray), cancellationToken).ConfigureAwait(false);
            var refreshed = new List<MusicCatalogEntry>(music.Count);

            foreach (MusicItem item in music)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string hash;
                try
                {
                    hash = await ComputeHashAsync(item.FilePath, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Le fichier a pu disparaître entre le scan et le calcul du hash.
                    continue;
                }

                long size = GetSize(item.FilePath);
                var shared = new SharedMusic(
                    hash,
                    item.Title,
                    item.Artist,
                    item.Album,
                    ToUInt64(item.Duration.TotalSeconds),
                    Path.GetFileName(item.FilePath),
                    ToUInt64(size));
                refreshed.Add(new MusicCatalogEntry(shared, item.FilePath));
            }

            // Deux chemins peuvent contenir le même fichier : une seule entrée par hash.
            MusicCatalogEntry[] entries = refreshed
                .GroupBy(entry => entry.Music.Hash, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.OrderBy(entry => entry.FilePath, StringComparer.OrdinalIgnoreCase).First())
                .ToArray();

            lock (_sync)
            {
                _entries = entries;
            }
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    /// <summary>Recherche insensible à la casse dans les métadonnées exposées.</summary>
    public IReadOnlyList<SharedMusic> Search(string? query, int maxResults = 100)
    {
        if (maxResults <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxResults));
        }

        string normalizedQuery = query?.Trim() ?? string.Empty;
        lock (_sync)
        {
            return _entries
                .Where(entry => normalizedQuery.Length == 0 || Matches(entry.Music, normalizedQuery))
                .Select(entry => entry.Music)
                .Take(maxResults)
                .ToArray();
        }
    }

    /// <summary>Retrouve une entrée locale à partir de son hash, sans exposer son chemin.</summary>
    public MusicCatalogEntry? FindByHash(string? hash)
    {
        string normalizedHash;
        try
        {
            normalizedHash = MusicHash.Normalize(hash);
        }
        catch (InvalidDataException)
        {
            return null;
        }

        lock (_sync)
        {
            return _entries.FirstOrDefault(entry =>
                string.Equals(entry.Music.Hash, normalizedHash, StringComparison.Ordinal));
        }
    }

    private static bool Matches(SharedMusic music, string query) =>
        Contains(music.Title, query) ||
        Contains(music.Artist, query) ||
        Contains(music.Album, query) ||
        Contains(music.FileName, query) ||
        Contains(music.Hash, query);

    private static bool Contains(string? value, string query) =>
        value?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;

    private static async Task<string> ComputeHashAsync(string filePath, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var hash = await Blake3.Hasher.HashAsync(stream, cancellationToken).ConfigureAwait(false);
        return MusicHash.Normalize(hash.ToString());
    }

    private static long GetSize(string filePath)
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

    private static ulong ToUInt64(double value) =>
        value <= 0 ? 0 : value >= ulong.MaxValue ? ulong.MaxValue : (ulong)value;

    private static ulong ToUInt64(long value) => value <= 0 ? 0 : (ulong)value;
}
