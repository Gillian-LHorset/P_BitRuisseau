using BitRuisseau.Core.Network.Proto;
using Google.Protobuf;

namespace BitRuisseau.Core.Network;

/// <summary>Traite les requêtes Protobuf reçues d'un pair.</summary>
public sealed class MusicProtocolHandler
{
    public const int ChunkSize = 256 * 1024;

    private readonly MusicCatalog _catalog;
    private readonly int _maxSearchResults;
    private readonly string _name;

    public MusicProtocolHandler(MusicCatalog catalog, int maxSearchResults = 100, string? name = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        if (maxSearchResults <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxSearchResults));
        }
        _maxSearchResults = maxSearchResults;
        _name = name ?? string.Empty;
    }

    public async Task<Response> HandleAsync(Request request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.SearchRequest is { } search)
        {
            var response = new Response
            {
                SearchResponse = new SearchResponse { Name = _name }
            };
            response.SearchResponse.Songs.AddRange(
                _catalog.Search(search.Query, _maxSearchResults).Select(MusicProtoMapper.ToProto));
            return response;
        }

        if (request.MusicRequest is { } musicRequest)
        {
            return await HandleMusicAsync(musicRequest, cancellationToken).ConfigureAwait(false);
        }

        return new Response();
    }

    private async Task<Response> HandleMusicAsync(MusicRequest request, CancellationToken cancellationToken)
    {
        if (request.Song is not { } song)
        {
            return new Response();
        }

        MusicCatalogEntry? entry = _catalog.FindByHash(song.Hash);
        if (entry is null)
        {
            return new Response();
        }

        long offset = (long)request.ChunkIndex * ChunkSize;
        await using var stream = new FileStream(
            entry.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        long length = stream.Length;
        if ((length == 0 && request.ChunkIndex != 0) || (length > 0 && offset >= length))
        {
            return new Response();
        }

        stream.Seek(offset, SeekOrigin.Begin);
        byte[] buffer = new byte[ChunkSize];
        int read = 0;
        while (read < buffer.Length)
        {
            int count = await stream.ReadAsync(buffer.AsMemory(read), cancellationToken).ConfigureAwait(false);
            if (count == 0)
            {
                break;
            }
            read += count;
        }

        return new Response
        {
            MusicResponse = new MusicResponse
            {
                FileName = entry.Music.FileName,
                Data = ByteString.CopyFrom(buffer, 0, read),
                IsLast = stream.Position >= length
            }
        };
    }
}
