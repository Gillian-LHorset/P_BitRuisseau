using BitRuisseau.Core.Network;
using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

public class P2PMdnsIntegrationTests
{
    [Fact]
    public async Task Mdns_DécouvreLesDeuxPairsLocaux()
    {
        if (!System.Net.Quic.QuicListener.IsSupported)
        {
            return;
        }

        using var serverFiles = new TempDirectory();
        using var clientFiles = new TempDirectory();
        var serverCatalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        var clientCatalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        await using var server = new P2PService(
            serverCatalog, Path.Combine(serverFiles.FullPath, "identity.bin"));
        await using var client = new P2PService(
            clientCatalog, Path.Combine(clientFiles.FullPath, "identity.bin"));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        await server.StartAsync(timeout.Token);
        await client.StartAsync(timeout.Token);
        string serverPeerId = server.ListenAddresses
            .First(address => address.Contains("/p2p/", StringComparison.Ordinal))
            .Split('/').Last();

        using var pollTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (!client.Peers.Any(peer => peer.Address.Contains(serverPeerId, StringComparison.Ordinal)))
        {
            await Task.Delay(250, pollTimeout.Token);
        }

        Assert.Contains(client.Peers, peer => peer.Address.Contains(serverPeerId, StringComparison.Ordinal));
    }
}
