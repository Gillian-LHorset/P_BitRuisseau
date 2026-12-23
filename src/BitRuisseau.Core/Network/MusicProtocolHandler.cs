using BitRuisseau.Core.Network.Proto;

namespace BitRuisseau.Core.Network;

/// <summary>Traite les requêtes Protobuf reçues d'un pair.</summary>
public sealed class MusicProtocolHandler
{
    private readonly MusicCatalog _catalog;
    private readonly int _maxSearchResults;

    public MusicProtocolHandler(MusicCatalog catalog, int maxSearchResults = 100)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        if (maxSearchResults <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxSearchResults));
        }
        _maxSearchResults = maxSearchResults;
    }

    public Task<Response> HandleAsync(Request request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.SearchRequest is { } search)
        {
            var response = new Response
            {
                SearchResponse = new SearchResponse()
            };
            response.SearchResponse.Songs.AddRange(
                _catalog.Search(search.Query, _maxSearchResults).Select(MusicProtoMapper.ToProto));
            return Task.FromResult(response);
        }

        // Le transfert de musique est ajouté dans l'étape suivante.
        return Task.FromResult(new Response());
    }
}
