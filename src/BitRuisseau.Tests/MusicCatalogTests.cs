using BitRuisseau.Core.Models;
using BitRuisseau.Core.Network;
using BitRuisseau.Core.Network.Proto;
using BitRuisseau.Core.Services;
using Google.Protobuf;
using Xunit;

namespace BitRuisseau.Tests;

public class MusicCatalogTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    [Fact]
    public async Task RefreshAsync_IndexeEtRechercheSansCasse()
    {
        string folder = _temp.CreateSubDirectory("musique");
        string path = Path.Combine(folder, "chanson.mp3");
        await File.WriteAllBytesAsync(path, new byte[] { 1, 2, 3, 4 });
        var catalog = new MusicCatalog(new MusicLibrary(new FakeMetadataReader()));

        await catalog.RefreshAsync(new[] { folder });

        MusicCatalogEntry entry = Assert.Single(catalog.Entries);
        Assert.Equal(path, entry.FilePath);
        Assert.Equal(64, entry.Music.Hash.Length);
        Assert.Equal("chanson.mp3", entry.Music.FileName);
        Assert.Equal("Album", entry.Music.Album);
        Assert.Single(catalog.Search("ARTISTE"));
        Assert.Same(entry, catalog.FindByHash(entry.Music.Hash.ToUpperInvariant()));
    }

    [Fact]
    public async Task RefreshAsync_DedupliqueLeMemeContenu()
    {
        string folder = _temp.CreateSubDirectory("doublons");
        byte[] content = { 5, 6, 7 };
        await File.WriteAllBytesAsync(Path.Combine(folder, "a.mp3"), content);
        await File.WriteAllBytesAsync(Path.Combine(folder, "b.mp3"), content);
        var catalog = new MusicCatalog(new MusicLibrary(new FakeMetadataReader()));

        await catalog.RefreshAsync(new[] { folder });

        Assert.Single(catalog.Entries);
    }

    [Fact]
    public void Protobuf_Schema_FaitAllerRetour()
    {
        var request = new Request
        {
            SearchRequest = new SearchRequest { Query = "daft" }
        };

        Request copy = Request.Parser.ParseFrom(request.ToByteArray());

        Assert.Equal("daft", copy.SearchRequest.Query);
    }

    public void Dispose() => _temp.Dispose();

    private sealed class FakeMetadataReader : IMusicMetadataReader
    {
        public MusicItem Read(string filePath) => new()
        {
            Title = Path.GetFileNameWithoutExtension(filePath),
            Artist = "Artiste",
            Album = "Album",
            Duration = TimeSpan.FromSeconds(12),
            SizeBytes = new FileInfo(filePath).Length,
            FilePath = filePath
        };
    }
}
