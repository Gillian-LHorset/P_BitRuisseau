using System.Collections.ObjectModel;
using System.Reflection;
using BitRuisseau.Core.Network;
using BitRuisseau.Core.Services;
using Multiformats.Address;
using Nethermind.Libp2p.Core;
using Nethermind.Libp2p.Core.Exceptions;
using Xunit;
using ProtoRequest = BitRuisseau.Core.Network.Proto.Request;

namespace BitRuisseau.Tests;

public class P2PServiceNetworkTests
{
    [Fact]
    public async Task SendAsync_ErreurDeDial_LeveIOException()
    {
        using var files = new TempDirectory();
        await using var service = CreateService(files.FullPath);
        var connectionError = new PeerConnectionException("La connexion a expiré.");
        SetLocalPeer(service, new FakeLocalPeer(connectionError));

        IOException exception = await Assert.ThrowsAsync<IOException>(() =>
            service.SendAsync(CreateAddress(), new ProtoRequest()));

        Assert.Same(connectionError, exception.InnerException);
    }

    [Fact]
    public async Task SendAsync_AnnulationDuDial_PropageOperationCanceledException()
    {
        using var files = new TempDirectory();
        await using var service = CreateService(files.FullPath);
        var cancellationError = new OperationCanceledException();
        SetLocalPeer(service, new FakeLocalPeer(cancellationError));

        OperationCanceledException exception = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.SendAsync(CreateAddress(), new ProtoRequest()));

        Assert.Same(cancellationError, exception);
    }

    [Fact]
    public async Task SendAsync_AdresseTcp_EstRefusee()
    {
        using var files = new TempDirectory();
        await using var service = CreateService(files.FullPath);
        string address = $"/ip4/127.0.0.1/tcp/1/p2p/{new Identity().PeerId}";

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            service.SendAsync(address, new ProtoRequest()));
    }

    [Fact]
    public async Task SearchPeer_ErreurTemporaireConserveUnPairNomme()
    {
        using var files = new TempDirectory();
        await using var service = CreateService(files.FullPath);
        string address = CreateAddress();
        string peerId = Multiaddress.Decode(address).GetPeerId()!.ToString();
        AddPeer(service, peerId, address, "Alice");
        SetLocalPeer(service, new FakeLocalPeer(new PeerConnectionException("Délai dépassé.")));

        await Assert.ThrowsAsync<IOException>(() =>
            service.SearchPeerWithSourceAsync(address, string.Empty));

        P2PPeer peer = Assert.Single(service.Peers);
        Assert.Equal("Alice", peer.Name);
        Assert.Equal(address, peer.Address);
    }

    [Fact]
    public async Task DisposeAsync_CanalDejaFerme_EstIgnore()
    {
        using var files = new TempDirectory();
        P2PService service = CreateService(files.FullPath);
        SetLocalPeer(service, new FakeLocalPeer(
            new PeerConnectionException(), new ChannelClosedException()));

        await service.DisposeAsync();

        Assert.NotNull(service.LastError);
    }

    private static P2PService CreateService(string directory) => new(
        new MusicCatalog(new MusicLibrary(new TagLibMetadataReader())),
        Path.Combine(directory, "identity.bin"));

    private static string CreateAddress() =>
        $"/ip4/127.0.0.1/udp/1/quic-v1/p2p/{new Identity().PeerId}";

    private static void AddPeer(P2PService service, string peerId, string address, string name) =>
        typeof(P2PService)
            .GetMethod("AddPeer", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(service, new object?[] { peerId, address, name, true });

    private static void SetLocalPeer(P2PService service, ILocalPeer peer) =>
        typeof(P2PService)
            .GetField("_localPeer", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(service, peer);

    private sealed class FakeLocalPeer : ILocalPeer
    {
        private readonly Exception _dialException;
        private readonly Exception? _disposeException;

        public FakeLocalPeer(Exception dialException, Exception? disposeException = null)
        {
            _dialException = dialException;
            _disposeException = disposeException;
        }

        public Identity Identity { get; } = new();
        public IReadOnlyList<ISession> Sessions => Array.Empty<ISession>();
        public ObservableCollection<Multiaddress> ListenAddresses { get; } = new();

        public event Connected? OnConnected
        {
            add { }
            remove { }
        }

        public Task<ISession> DialAsync(Multiaddress addr, CancellationToken token = default) =>
            Task.FromException<ISession>(_dialException);

        public Task<ISession> DialAsync(
            Multiaddress[] samePeerAddrs, CancellationToken token = default) =>
            Task.FromException<ISession>(_dialException);

        public Task<ISession> DialAsync(PeerId peerId, CancellationToken token = default) =>
            Task.FromException<ISession>(_dialException);

        public Task StartListenAsync(
            Multiaddress[]? addrs = null, CancellationToken token = default) => Task.CompletedTask;

        public T? GetProtocol<T>() where T : class, IProtocol => null;

        public ValueTask DisposeAsync() => _disposeException is null
            ? default
            : new ValueTask(Task.FromException(_disposeException));
    }
}
