using BitRuisseau.Core.Network;
using BitRuisseau.Core.Network.Proto;
using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

public class MusicDownloadManagerTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    [Fact]
    public async Task DownloadAsync_FichierMultiChunks_ConserveLeContenu()
    {
        string sourcePath = TestAudioFactory.CreateMp3(
            _temp.FullPath, "grosse-musique.mp3", title: "Grosse musique", frames: 500);
        var catalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        await catalog.RefreshAsync(new[] { _temp.FullPath });
        MusicCatalogEntry entry = Assert.Single(catalog.Entries);
        var manager = new MusicDownloadManager(new LocalTransport(new MusicProtocolHandler(catalog)));
        string destination = _temp.CreateSubDirectory("downloads");

        string downloadedPath = await manager.DownloadAsync("local", entry.Music, destination);

        Assert.Equal(
            await File.ReadAllBytesAsync(sourcePath),
            await File.ReadAllBytesAsync(downloadedPath));
        Assert.DoesNotContain(".part", downloadedPath, StringComparison.Ordinal);
    }

    public void Dispose() => _temp.Dispose();

    private sealed class LocalTransport : IP2PTransport
    {
        private readonly MusicProtocolHandler _handler;

        public LocalTransport(MusicProtocolHandler handler) => _handler = handler;

        public Task<Response> SendAsync(
            string peerAddress, Request request, CancellationToken cancellationToken = default) =>
            _handler.HandleAsync(request, cancellationToken);
    }
}
