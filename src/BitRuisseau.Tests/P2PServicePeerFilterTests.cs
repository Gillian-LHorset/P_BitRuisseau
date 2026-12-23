using System.Reflection;
using BitRuisseau.Core.Network;
using BitRuisseau.Core.Services;
using Multiformats.Address;
using Nethermind.Libp2p.Core;
using Nethermind.Libp2p.Core.Discovery;
using Xunit;

namespace BitRuisseau.Tests;

public class P2PServicePeerFilterTests
{
    [Fact]
    public async Task OnNewPeer_IgnoreUnPairSansProtocoleBitRuisseau()
    {
        using var files = new TempDirectory();
        await using var service = new P2PService(
            new MusicCatalog(new MusicLibrary(new TagLibMetadataReader())),
            Path.Combine(files.FullPath, "identity.bin"));
        var identity = new Identity();
        string peerId = identity.PeerId.ToString();
        string address = $"/ip4/127.0.0.1/udp/1/quic-v1/p2p/{peerId}";

        InvokeOnNewPeer(service, address);
        Assert.Single(service.Peers);

        GetPeerStore(service).SetSupportedProtocols(identity.PeerId, new[] { "/foreign/1.0.0" });

        Assert.Empty(service.Peers);
    }

    [Fact]
    public async Task SearchPeerWithSourceAsync_EchecRetireLaConnexion()
    {
        if (!System.Net.Quic.QuicListener.IsSupported)
        {
            return;
        }

        using var files = new TempDirectory();
        await using var service = new P2PService(
            new MusicCatalog(new MusicLibrary(new TagLibMetadataReader())),
            Path.Combine(files.FullPath, "identity.bin"));
        await service.StartAsync(enableMdns: false);
        var identity = new Identity();
        string address = $"/ip4/127.0.0.1/tcp/1/p2p/{identity.PeerId}";
        InvokeOnNewPeer(service, address);
        Assert.Single(service.Peers);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await Assert.ThrowsAnyAsync<Exception>(() =>
            service.SearchPeerWithSourceAsync(address, string.Empty, timeout.Token));

        Assert.Empty(service.Peers);
    }

    private static void InvokeOnNewPeer(P2PService service, string address)
    {
        typeof(P2PService)
            .GetMethod("OnNewPeer", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(service, new object[] { new[] { Multiaddress.Decode(address) } });
    }

    private static IPeerStore GetPeerStore(P2PService service) =>
        (IPeerStore)typeof(P2PService)
            .GetField("_peerStore", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(service)!;
}
