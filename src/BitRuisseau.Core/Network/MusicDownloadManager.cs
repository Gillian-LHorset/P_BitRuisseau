using BitRuisseau.Core.Network.Proto;

namespace BitRuisseau.Core.Network;

/// <summary>Télécharge une musique par chunks et vérifie son intégrité.</summary>
public sealed class MusicDownloadManager
{
    public const long DefaultMaxFileSizeBytes = 2L * 1024 * 1024 * 1024;
    public static readonly TimeSpan DefaultDownloadTimeout = TimeSpan.FromMinutes(10);

    private readonly IP2PTransport _transport;
    private readonly long _maxFileSizeBytes;
    private readonly TimeSpan _downloadTimeout;

    public MusicDownloadManager(
        IP2PTransport transport,
        long maxFileSizeBytes = DefaultMaxFileSizeBytes,
        TimeSpan? downloadTimeout = null)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        if (maxFileSizeBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxFileSizeBytes));
        }
        _maxFileSizeBytes = maxFileSizeBytes;
        _downloadTimeout = downloadTimeout ?? DefaultDownloadTimeout;
        if (_downloadTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(downloadTimeout));
        }
    }

    public async Task<string> DownloadAsync(
        string peerAddress,
        SharedMusic music,
        string destinationDirectory,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(peerAddress))
        {
            throw new ArgumentException("L'adresse du pair est obligatoire.", nameof(peerAddress));
        }
        ArgumentNullException.ThrowIfNull(music);
        music = music with { Hash = MusicHash.Normalize(music.Hash) };
        if (string.IsNullOrWhiteSpace(destinationDirectory))
        {
            throw new ArgumentException("Le dossier de destination est obligatoire.", nameof(destinationDirectory));
        }
        if (music.SizeBytes > (ulong)_maxFileSizeBytes)
        {
            throw new InvalidDataException("La taille déclarée par le pair dépasse la limite autorisée.");
        }

        Directory.CreateDirectory(destinationDirectory);
        string destinationPath = GetAvailablePath(destinationDirectory, GetSafeFileName(music));
        string temporaryPath = destinationPath + "." + Guid.NewGuid().ToString("N") + ".part";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_downloadTimeout);
        CancellationToken downloadToken = timeout.Token;
        ulong expectedChunks = GetExpectedChunkCount(music.SizeBytes);

        try
        {
            await using (var output = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                uint chunkIndex = 0;
                while (true)
                {
                    downloadToken.ThrowIfCancellationRequested();
                    if ((ulong)chunkIndex >= expectedChunks)
                    {
                        throw new InvalidDataException("Le pair a envoyé plus de chunks que prévu.");
                    }

                    var request = new Request
                    {
                        MusicRequest = new MusicRequest
                        {
                            Song = MusicProtoMapper.ToProto(music),
                            ChunkIndex = chunkIndex
                        }
                    };
                    Response response = await _transport.SendAsync(
                        peerAddress, request, downloadToken).ConfigureAwait(false);
                    if (response.MusicResponse is not { } chunk)
                    {
                        throw new InvalidDataException("Le pair ne dispose pas de ce chunk ou de cette musique.");
                    }

                    ValidateChunk(chunk, music);
                    if (output.Length + chunk.Data.Length > (long)music.SizeBytes)
                    {
                        throw new InvalidDataException("Le pair a envoyé trop de données.");
                    }

                    await output.WriteAsync(chunk.Data.Memory, downloadToken).ConfigureAwait(false);
                    if (chunk.IsLast)
                    {
                        break;
                    }
                    if (chunkIndex == uint.MaxValue)
                    {
                        throw new InvalidDataException("Le nombre de chunks est trop grand.");
                    }
                    chunkIndex++;
                }
                await output.FlushAsync(downloadToken).ConfigureAwait(false);
            }

            if (new FileInfo(temporaryPath).Length != (long)music.SizeBytes)
            {
                throw new InvalidDataException("La taille du fichier téléchargé est incorrecte.");
            }

            string hash = await ComputeHashAsync(temporaryPath, downloadToken).ConfigureAwait(false);
            if (!string.Equals(hash, music.Hash, StringComparison.Ordinal))
            {
                throw new InvalidDataException("L'empreinte du fichier téléchargé est incorrecte.");
            }

            File.Move(temporaryPath, destinationPath);
            return destinationPath;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeout.IsCancellationRequested)
        {
            TryDelete(temporaryPath);
            throw new TimeoutException("Le téléchargement a expiré.");
        }
        catch
        {
            TryDelete(temporaryPath);
            throw;
        }
    }

    private static ulong GetExpectedChunkCount(ulong size) => size == 0
        ? 1UL
        : size / (ulong)MusicProtocolHandler.ChunkSize +
          (size % (ulong)MusicProtocolHandler.ChunkSize == 0 ? 0UL : 1UL);

    private static void ValidateChunk(MusicResponse chunk, SharedMusic music)
    {
        if (chunk.Data.Length > MusicProtocolHandler.ChunkSize)
        {
            throw new InvalidDataException("Le chunk reçu est trop grand.");
        }
        if (!string.IsNullOrEmpty(chunk.FileName) &&
            !string.Equals(chunk.FileName, music.FileName, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Le nom du fichier reçu ne correspond pas à la demande.");
        }
        if (!chunk.IsLast && chunk.Data.Length != MusicProtocolHandler.ChunkSize)
        {
            throw new InvalidDataException("Un chunk incomplet a été reçu avant la fin du fichier.");
        }
    }

    private static string GetSafeFileName(SharedMusic music)
    {
        const string fallback = "musique.download";
        if (string.IsNullOrWhiteSpace(music.FileName))
        {
            return fallback;
        }

        try
        {
            string normalized = music.FileName
                .Replace('\\', Path.DirectorySeparatorChar)
                .Replace('/', Path.DirectorySeparatorChar);
            string fileName = Path.GetFileName(normalized);
            if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or ".." || Path.IsPathRooted(fileName))
            {
                return fallback;
            }
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                fileName = fileName.Replace(invalid, '_');
            }
            return string.IsNullOrWhiteSpace(fileName) ? fallback : fileName;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return fallback;
        }
    }

    private static string GetAvailablePath(string directory, string fileName)
    {
        string root = Path.GetFullPath(directory);
        string candidate = CombineInside(root, fileName);
        for (int index = 1; File.Exists(candidate); index++)
        {
            candidate = CombineInside(root,
                $"{Path.GetFileNameWithoutExtension(fileName)} ({index}){Path.GetExtension(fileName)}");
        }
        return candidate;
    }

    private static string CombineInside(string root, string fileName)
    {
        string candidate = Path.GetFullPath(Path.Combine(root, fileName));
        string rootWithSeparator = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        if (!candidate.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Le nom du fichier sort du dossier de destination.");
        }
        return candidate;
    }

    private static async Task<string> ComputeHashAsync(string filePath, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var hash = await Blake3.Hasher.HashAsync(stream, cancellationToken).ConfigureAwait(false);
        return hash.ToString();
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Le fichier temporaire sera nettoyé plus tard si la suppression échoue.
        }
    }
}
