using BitRuisseau.Core.Network;
using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

public class P2PServiceIntegrationTests
{
    [Fact]
    public async Task SearchAndDownload_EntreDeuxPairsLocaux_Fonctionne()
    {
        if (!System.Net.Quic.QuicListener.IsSupported)
        {
            return; // Test d'intégration réservé aux plateformes avec support QUIC.
        }

        using var serverFiles = new TempDirectory();
        using var clientFiles = new TempDirectory();
        string serverMusicPath = TestAudioFactory.CreateMp3(
            serverFiles.FullPath, "da-funk.mp3", title: "Da Funk", artist: "Daft Punk", frames: 2000);
        var serverCatalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        var clientCatalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        await serverCatalog.RefreshAsync(new[] { serverFiles.FullPath });

        await using var server = new P2PService(
            serverCatalog, Path.Combine(serverFiles.FullPath, "identity.bin"), name: "Serveur");
        await using var client = new P2PService(
            clientCatalog, Path.Combine(clientFiles.FullPath, "identity.bin"));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));

        await server.StartAsync(timeout.Token, enableMdns: false);
        await client.StartAsync(timeout.Token, enableMdns: false);
        Assert.All(server.ListenAddresses, item =>
        {
            Assert.Contains("/udp/", item);
            Assert.DoesNotContain("/tcp/", item);
        });
        Assert.All(client.ListenAddresses, item =>
        {
            Assert.Contains("/udp/", item);
            Assert.DoesNotContain("/tcp/", item);
        });
        string address = server.ListenAddresses.First(item => item.Contains("/p2p/", StringComparison.Ordinal))
            .Replace("/ip4/0.0.0.0/", "/ip4/127.0.0.1/", StringComparison.Ordinal);

        IReadOnlyList<P2PMusicResult> results = await client.SearchPeerWithSourceAsync(
            address, "Daft", timeout.Token);
        P2PMusicResult result = Assert.Single(results);
        Assert.Equal("Serveur", result.Peer.Name);
        string serverPeerId = address.Split('/').Last();
        P2PPeer[] matchingPeers = client.Peers.Where(peer => peer.PeerId == serverPeerId).ToArray();
        P2PPeer serverPeer = Assert.Single(matchingPeers);
        Assert.Equal(address, serverPeer.Address);
        Assert.True(serverPeer.IsReachable);
        Assert.Equal("Serveur", serverPeer.Name);
        string downloadDirectory = clientFiles.CreateSubDirectory("downloads");
        string downloadedPath = await client.DownloadAsync(result, downloadDirectory, timeout.Token);

        Assert.Equal("Da Funk", result.Music.Title);
        Assert.Equal(
            await File.ReadAllBytesAsync(serverMusicPath),
            await File.ReadAllBytesAsync(downloadedPath));
    }
}
