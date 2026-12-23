using BitRuisseau.Core.Network;
using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

public class P2PServiceIntegrationTests
{
    [Fact]
    public async Task SearchPeerAsync_EntreDeuxPairsLocaux_RetourneLeCatalogue()
    {
        if (!System.Net.Quic.QuicListener.IsSupported)
        {
            return; // Test d'intégration réservé aux plateformes avec support QUIC.
        }

        using var serverFiles = new TempDirectory();
        using var clientFiles = new TempDirectory();
        TestAudioFactory.CreateMp3(
            serverFiles.FullPath, "da-funk.mp3", title: "Da Funk", artist: "Daft Punk");
        var serverCatalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        var clientCatalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        await serverCatalog.RefreshAsync(new[] { serverFiles.FullPath });

        await using var server = new P2PService(
            serverCatalog, Path.Combine(serverFiles.FullPath, "identity.bin"));
        await using var client = new P2PService(
            clientCatalog, Path.Combine(clientFiles.FullPath, "identity.bin"));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));

        await server.StartAsync(timeout.Token, enableMdns: false);
        await client.StartAsync(timeout.Token, enableMdns: false);
        string address = server.ListenAddresses.First(item => item.Contains("/p2p/", StringComparison.Ordinal))
            .Replace("/ip4/0.0.0.0/", "/ip4/127.0.0.1/", StringComparison.Ordinal);

        IReadOnlyList<SharedMusic> results = await client.SearchPeerAsync(
            address, "Daft", timeout.Token);

        SharedMusic result = Assert.Single(results);
        Assert.Equal("Da Funk", result.Title);
    }
}
