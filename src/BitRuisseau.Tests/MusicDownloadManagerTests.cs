using BitRuisseau.Core.Network;
using BitRuisseau.Core.Network.Proto;
using BitRuisseau.Core.Services;
using Google.Protobuf;
using Xunit;

namespace BitRuisseau.Tests;

public class MusicDownloadManagerTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    [Fact]
    public async Task DownloadAsync_FichierMultiChunks_ConserveLeContenu()
    {
        string sourcePath = TestAudioFactory.CreateMp3(
            _temp.FullPath, "grosse-musique.mp3", title: "Grosse musique", frames: 2000);
        Assert.True(new FileInfo(sourcePath).Length > MusicProtocolHandler.ChunkSize);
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

    [Fact]
    public async Task DownloadAsync_TailleDeclareeTropGrande_EstRefusee()
    {
        var catalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        var manager = new MusicDownloadManager(
            new LocalTransport(new MusicProtocolHandler(catalog)), maxFileSizeBytes: 1024);
        var music = new SharedMusic(new string('a', 64), "Titre", "Artiste", "Album",
            1, "musique.mp3", 1025);
        string destination = _temp.CreateSubDirectory("refuse");

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            manager.DownloadAsync("local", music, destination));

        Assert.Empty(Directory.EnumerateFiles(destination));
    }

    [Fact]
    public async Task DownloadAsync_NomVide_UtiliseUnNomSureEtResteDansDestination()
    {
        byte[] content = { 1, 2, 3 };
        var music = new SharedMusic(Blake3.Hasher.Hash(content).ToString(), "Titre", "Artiste", "Album",
            1, string.Empty, (ulong)content.Length);
        var manager = new MusicDownloadManager(new SingleChunkTransport(content));
        string destination = _temp.CreateSubDirectory("nom-sure");

        string path = await manager.DownloadAsync("local", music, destination);

        Assert.Equal("musique.download", Path.GetFileName(path));
        Assert.StartsWith(Path.GetFullPath(destination), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(content, await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task DownloadAsync_Timeout_NettoyeLeFichierTemporaire()
    {
        byte[] content = { 1 };
        var music = new SharedMusic(Blake3.Hasher.Hash(content).ToString(), "Titre", "Artiste", "Album",
            1, "musique.mp3", 1);
        var manager = new MusicDownloadManager(new SlowTransport(), downloadTimeout: TimeSpan.FromMilliseconds(50));
        string destination = _temp.CreateSubDirectory("timeout");

        await Assert.ThrowsAsync<TimeoutException>(() =>
            manager.DownloadAsync("local", music, destination));

        Assert.Empty(Directory.EnumerateFiles(destination));
    }

    public void Dispose() => _temp.Dispose();

    private sealed class SingleChunkTransport : IP2PTransport
    {
        private readonly byte[] _content;

        public SingleChunkTransport(byte[] content) => _content = content;

        public Task<Response> SendAsync(
            string peerAddress, Request request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new Response
            {
                MusicResponse = new MusicResponse
                {
                    Data = ByteString.CopyFrom(_content),
                    IsLast = true
                }
            });
    }

    private sealed class SlowTransport : IP2PTransport
    {
        public async Task<Response> SendAsync(
            string peerAddress, Request request, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new Response();
        }
    }

    private sealed class LocalTransport : IP2PTransport
    {
        private readonly MusicProtocolHandler _handler;

        public LocalTransport(MusicProtocolHandler handler) => _handler = handler;

        public Task<Response> SendAsync(
            string peerAddress, Request request, CancellationToken cancellationToken = default) =>
            _handler.HandleAsync(request, cancellationToken);
    }
}
