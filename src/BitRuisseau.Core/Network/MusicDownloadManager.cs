using BitRuisseau.Core.Network.Proto;

namespace BitRuisseau.Core.Network;

/// <summary>Télécharge une musique par chunks et vérifie son intégrité.</summary>
public sealed class MusicDownloadManager
{
    private readonly IP2PTransport _transport;

    public MusicDownloadManager(IP2PTransport transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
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
        if (string.IsNullOrWhiteSpace(destinationDirectory))
        {
            throw new ArgumentException("Le dossier de destination est obligatoire.", nameof(destinationDirectory));
        }
        if (music.SizeBytes > (ulong)long.MaxValue)
        {
            throw new InvalidDataException("La musique est trop grande pour ce système.");
        }

        Directory.CreateDirectory(destinationDirectory);
        string destinationPath = GetAvailablePath(destinationDirectory, GetSafeFileName(music));
        string temporaryPath = destinationPath + "." + Guid.NewGuid().ToString("N") + ".part";

        try
        {
            await using (var output = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                uint chunkIndex = 0;
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var request = new Request
                    {
                        MusicRequest = new MusicRequest
                        {
                            Song = MusicProtoMapper.ToProto(music),
                            ChunkIndex = chunkIndex
                        }
                    };
                    Response response = await _transport.SendAsync(
                        peerAddress, request, cancellationToken).ConfigureAwait(false);
                    if (response.MusicResponse is not { } chunk)
                    {
                        throw new InvalidDataException("Le pair ne dispose pas de ce chunk ou de cette musique.");
                    }

                    ValidateChunk(chunk, music);
                    if (output.Length + chunk.Data.Length > (long)music.SizeBytes)
                    {
                        throw new InvalidDataException("Le pair a envoyé trop de données.");
                    }

                    await output.WriteAsync(chunk.Data.Memory, cancellationToken).ConfigureAwait(false);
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
                await output.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            if (new FileInfo(temporaryPath).Length != (long)music.SizeBytes)
            {
                throw new InvalidDataException("La taille du fichier téléchargé est incorrecte.");
            }

            string hash = await ComputeHashAsync(temporaryPath, cancellationToken).ConfigureAwait(false);
            if (!string.Equals(hash, music.Hash, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("L'empreinte du fichier téléchargé est incorrecte.");
            }

            File.Move(temporaryPath, destinationPath);
            return destinationPath;
        }
        catch
        {
            TryDelete(temporaryPath);
            throw;
        }
    }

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
        string normalized = music.FileName
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);
        string fileName = Path.GetFileName(normalized);
        return string.IsNullOrWhiteSpace(fileName) ? "musique-" + music.Hash : fileName;
    }

    private static string GetAvailablePath(string directory, string fileName)
    {
        string candidate = Path.Combine(directory, fileName);
        for (int index = 1; File.Exists(candidate); index++)
        {
            candidate = Path.Combine(directory,
                $"{Path.GetFileNameWithoutExtension(fileName)} ({index}){Path.GetExtension(fileName)}");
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
