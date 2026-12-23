using BitRuisseau.Core.Network;
using BitRuisseau.Core.Network.Proto;
using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

public class MusicProtocolHandlerTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    [Fact]
    public async Task HandleAsync_SearchRequest_RetourneLesMusiquesDuCatalogue()
    {
        string path = TestAudioFactory.CreateMp3(
            _temp.FullPath, "da-funk.mp3", title: "Da Funk", artist: "Daft Punk");
        var catalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        await catalog.RefreshAsync(new[] { _temp.FullPath });
        var handler = new MusicProtocolHandler(catalog);
        var request = new Request
        {
            SearchRequest = new SearchRequest { Query = "daft" }
        };

        Response response = await handler.HandleAsync(request);

        Song song = Assert.Single(response.SearchResponse.Songs);
        Assert.Equal("Da Funk", song.Title);
        Assert.Equal("Daft Punk", song.Artist);
        Assert.Equal(Path.GetFileName(path), song.FileName);
        Assert.Equal(64, song.Hash.Length);
    }

    [Fact]
    public async Task HandleAsync_RequeteVide_RetourneUneReponseVide()
    {
        var catalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        var handler = new MusicProtocolHandler(catalog);

        Response response = await handler.HandleAsync(new Request());

        Assert.Equal(Response.BodyOneofCase.None, response.BodyCase);
    }

    public void Dispose() => _temp.Dispose();
}
