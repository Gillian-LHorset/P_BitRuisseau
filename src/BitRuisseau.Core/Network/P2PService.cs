using System.Collections.Concurrent;
using Google.Protobuf;
using Microsoft.Extensions.DependencyInjection;
using Multiformats.Address;
using Nethermind.Libp2p;
using Nethermind.Libp2p.Core;
using Nethermind.Libp2p.Core.Discovery;
using Nethermind.Libp2p.Core.Exceptions;
using Nethermind.Libp2p.Protocols;
using ProtoRequest = BitRuisseau.Core.Network.Proto.Request;
using ProtoResponse = BitRuisseau.Core.Network.Proto.Response;
using ProtoSearchRequest = BitRuisseau.Core.Network.Proto.SearchRequest;

namespace BitRuisseau.Core.Network;

/// <summary>
/// Service libp2p local : écoute QUIC, découvre les pairs en mDNS et
/// expose la recherche et le téléchargement de musiques entre pairs.
/// </summary>
public sealed class P2PService : IAsyncDisposable, IP2PTransport, IP2PService
{
    public const string ProtocolId = BitRuisseauProtocol.ProtocolId;
    public const string ListenAddress = "/ip4/0.0.0.0/udp/0/quic-v1";
    public const int MaxRequestBytes = BitRuisseauProtocol.MaxRequestBytes;
    public const int MaxResponseBytes = BitRuisseauProtocol.MaxResponseBytes;
    public static readonly TimeSpan PeerExpiration = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan SearchTimeout = TimeSpan.FromSeconds(15);

    private readonly MusicCatalog _catalog;
    private readonly MusicProtocolHandler _handler;
    private readonly MusicDownloadManager _downloadManager;
    private readonly string _identityFilePath;
    private readonly ServiceProvider _provider;
    private readonly IPeerFactory _peerFactory;
    private readonly IPeerStore _peerStore;
    private readonly MDnsDiscoveryProtocol _mdns;
    private readonly ConcurrentDictionary<string, P2PPeer> _peers = new();
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
    private ILocalPeer? _localPeer;
    private string? _localPeerId;
    private bool _mdnsStarted;
    private bool _disposed;

    public P2PService(MusicCatalog catalog, string? identityFilePath = null, string? name = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _handler = new MusicProtocolHandler(catalog, name: name ?? Environment.UserName);
        _identityFilePath = identityFilePath ?? DefaultIdentityPath();
        _provider = new ServiceCollection()
            .AddLibp2p(builder => builder
                .WithQuic()
                .AddProtocol(new BitRuisseauProtocol(_handler)))
            .BuildServiceProvider();
        _peerFactory = _provider.GetRequiredService<IPeerFactory>();
        _peerStore = _provider.GetRequiredService<IPeerStore>();
        _mdns = _provider.GetRequiredService<MDnsDiscoveryProtocol>();
        _downloadManager = new MusicDownloadManager(this);
    }

    public event EventHandler? PeersChanged;

    public IReadOnlyList<P2PPeer> Peers
    {
        get
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            foreach (KeyValuePair<string, P2PPeer> pair in _peers)
            {
                if (now - pair.Value.LastSeen > PeerExpiration ||
                    !IsQuicUdpAddress(pair.Value.Address) ||
                    IsKnownUnsupported(pair.Value.PeerId))
                {
                    _peers.TryRemove(pair.Key, out _);
                }
            }
            return _peers.Values
                .Where(peer => IsQuicUdpAddress(peer.Address) && !IsKnownUnsupported(peer.PeerId))
                .GroupBy(peer => peer.PeerId, StringComparer.Ordinal)
                .Select(group => group
                    .OrderByDescending(peer => peer.IsReachable)
                    .ThenByDescending(peer => peer.Address.Contains("/quic-v1/", StringComparison.Ordinal))
                    .ThenByDescending(peer => !string.IsNullOrWhiteSpace(peer.Name))
                    .ThenByDescending(peer => peer.LastSeen)
                    .ThenBy(peer => peer.Address, StringComparer.Ordinal)
                    .First())
                .OrderBy(peer => peer.PeerId, StringComparer.Ordinal)
                .ToArray();
        }
    }

    public IReadOnlyList<string> ListenAddresses => _localPeer?.ListenAddresses
        .Select(address => address.ToString())
        .ToArray() ?? Array.Empty<string>();

    public string? LastError { get; private set; }

    /// <summary>Démarre l'écoute QUIC puis, si demandée, la découverte mDNS.</summary>
    public async Task StartAsync(CancellationToken cancellationToken = default, bool enableMdns = true)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_localPeer is not null)
            {
                return;
            }

            Identity identity = await LoadIdentityAsync(cancellationToken).ConfigureAwait(false);
            ILocalPeer peer = _peerFactory.Create(identity);
            _localPeerId = peer.Identity.PeerId.ToString();
            _peerStore.OnNewPeer += OnNewPeer;
            peer.OnConnected += OnConnected;
            try
            {
                await peer.StartListenAsync(
                    new[] { Multiaddress.Decode(ListenAddress) }, cancellationToken).ConfigureAwait(false);
                if (enableMdns)
                {
                    await _mdns.StartDiscoveryAsync(peer.ListenAddresses, cancellationToken).ConfigureAwait(false);
                    _mdnsStarted = true;
                }
                _localPeer = peer;
            }
            catch
            {
                _peerStore.OnNewPeer -= OnNewPeer;
                peer.OnConnected -= OnConnected;
                _localPeerId = null;
                await peer.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    /// <summary>Actualise les musiques locales exposées aux pairs.</summary>
    public Task RefreshCatalogAsync(IEnumerable<string> folders, CancellationToken cancellationToken = default) =>
        _catalog.RefreshAsync(folders, cancellationToken);

    /// <summary>Recherche auprès de tous les pairs actuellement connus.</summary>
    public async Task<IReadOnlyList<SharedMusic>> SearchAsync(
        string query, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<P2PMusicResult> results = await SearchWithSourceAsync(query, cancellationToken)
            .ConfigureAwait(false);
        return results.Select(result => result.Music).ToArray();
    }

    /// <summary>Recherche en conservant le pair source de chaque résultat.</summary>
    public async Task<IReadOnlyList<P2PMusicResult>> SearchWithSourceAsync(
        string query, CancellationToken cancellationToken = default)
    {
        GetLocalPeer();
        LastError = null;
        P2PPeer[] peers = Peers.ToArray();
        if (peers.Length == 0)
        {
            return Array.Empty<P2PMusicResult>();
        }

        var searches = peers.Select(peer => SearchPeerSafelyAsync(peer, query, cancellationToken));
        var responses = await Task.WhenAll(searches).ConfigureAwait(false);

        return responses
            .SelectMany(response => response)
            .GroupBy(result => result.Music.Hash, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToArray();
    }

    private async Task<IReadOnlyList<P2PMusicResult>> SearchPeerSafelyAsync(
        P2PPeer peer, string query, CancellationToken cancellationToken)
    {
        try
        {
            return await SearchPeerWithSourceAsync(peer.Address, query, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // SearchPeerWithSourceAsync ne retire que les pairs invalides ou
            // inconnus ; une erreur temporaire ne fait pas disparaître un pair nommé.
            LastError = exception.Message;
            return Array.Empty<P2PMusicResult>();
        }
    }

    /// <summary>Recherche auprès d'un pair à une multiadresse explicite.</summary>
    public async Task<IReadOnlyList<SharedMusic>> SearchPeerAsync(
        string peerAddress, string query, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<P2PMusicResult> results = await SearchPeerWithSourceAsync(
            peerAddress, query, cancellationToken).ConfigureAwait(false);
        return results.Select(result => result.Music).ToArray();
    }

    /// <summary>Recherche en conservant l'identité et l'adresse du pair source.</summary>
    public async Task<IReadOnlyList<P2PMusicResult>> SearchPeerWithSourceAsync(
        string peerAddress, string query, CancellationToken cancellationToken = default)
    {
        Multiaddress address = Multiaddress.Decode(peerAddress);
        string? peerId = address.GetPeerId()?.ToString() ??
            throw new ArgumentException("L'adresse du pair doit contenir son PeerId.", nameof(peerAddress));
        var request = new ProtoRequest
        {
            SearchRequest = new ProtoSearchRequest { Query = query ?? string.Empty }
        };

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SearchTimeout);
        try
        {
            ProtoResponse response = await SendAsync(peerAddress, request, timeout.Token).ConfigureAwait(false);
            if (response.SearchResponse is not { } searchResponse)
            {
                throw new InvalidDataException("Le pair n'a pas répondu au protocole BitRuisseau.");
            }

            AddPeer(peerId, peerAddress, searchResponse.Name, isReachable: true);
            P2PPeer peer = _peers[peerAddress];
            PeersChanged?.Invoke(this, EventArgs.Empty);

            return searchResponse.Songs
                .Select(song => new P2PMusicResult(MusicProtoMapper.ToSharedMusic(song), peer))
                .ToArray();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Annulation volontaire : ne pas supprimer un pair encore valide.
            throw;
        }
        catch (Exception exception)
        {
            LastError = exception.Message;
            if (_peers.TryGetValue(peerAddress, out P2PPeer? peer) &&
                string.Equals(peer.PeerId, peerId, StringComparison.Ordinal) &&
                ShouldRemovePeer(peer, exception))
            {
                RemovePeer(peerId, peerAddress);
            }
            throw;
        }
    }

    /// <summary>Envoie une requête Protobuf à un pair.</summary>
    public async Task<ProtoResponse> SendAsync(
        string peerAddress, ProtoRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsQuicUdpAddress(peerAddress))
        {
            throw new InvalidDataException("BitRuisseau utilise uniquement QUIC sur UDP.");
        }

        ILocalPeer localPeer = GetLocalPeer();
        ISession? session = null;
        try
        {
            session = await localPeer.DialAsync(
                Multiaddress.Decode(peerAddress), cancellationToken).ConfigureAwait(false);
            return await session.DialAsync<
                BitRuisseauProtocol,
                ProtoRequest,
                ProtoResponse>(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Libp2pException exception)
        {
            // Le dial initial peut échouer avant l'appel au protocole.
            throw new IOException("La communication avec le pair a été interrompue.", exception);
        }
        finally
        {
            if (session is not null)
            {
                try
                {
                    await session.DisconnectAsync().ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    // La déconnexion est au mieux : elle ne doit pas masquer la réponse.
                    LastError = exception.Message;
                }
            }
        }
    }

    public async Task<string> DownloadAsync(
        P2PMusicResult result,
        string destinationDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        try
        {
            return await _downloadManager.DownloadAsync(
                result.Peer.Address, result.Music, destinationDirectory, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            if (ShouldRemovePeer(result.Peer, exception))
            {
                RemovePeer(result.Peer);
            }
            throw;
        }
    }

    public async Task<string> DownloadAsync(
        string peerAddress,
        SharedMusic music,
        string destinationDirectory,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _downloadManager.DownloadAsync(
                peerAddress, music, destinationDirectory, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            if (_peers.TryGetValue(peerAddress, out P2PPeer? peer) &&
                ShouldRemovePeer(peer, exception))
            {
                RemovePeer(peerAddress);
            }
            throw;
        }
    }

    private ILocalPeer GetLocalPeer() => _localPeer ??
        throw new InvalidOperationException("Le service P2P doit être démarré avant une opération réseau.");

    private async Task<Identity> LoadIdentityAsync(CancellationToken cancellationToken)
    {
        if (File.Exists(_identityFilePath))
        {
            byte[] privateKey = await File.ReadAllBytesAsync(_identityFilePath, cancellationToken).ConfigureAwait(false);
            if (privateKey.Length == 0)
            {
                throw new InvalidDataException("Le fichier d'identité P2P est vide.");
            }
            return new Identity(privateKey);
        }

        var identity = new Identity();
        byte[] key = identity.PrivateKey?.Data.ToByteArray() ??
            throw new InvalidOperationException("La clé privée libp2p est indisponible.");
        string? directory = Path.GetDirectoryName(_identityFilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        await File.WriteAllBytesAsync(_identityFilePath, key, cancellationToken).ConfigureAwait(false);
        return identity;
    }

    private void OnNewPeer(Multiaddress[] addresses)
    {
        foreach (Multiaddress address in addresses)
        {
            string? peerId = address.GetPeerId()?.ToString();
            string addressText = address.ToString();
            if (peerId is null || peerId == _localPeerId ||
                !IsQuicUdpAddress(addressText) || IsKnownUnsupported(peerId))
            {
                continue;
            }
            AddPeer(peerId, addressText);
        }
        PeersChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Ajoute aussi les pairs qui se connectent à notre écoute.</summary>
    private void OnConnected(ISession session)
    {
        string peerId = session.RemotePeerId.ToString();
        if (peerId == _localPeerId || IsKnownUnsupported(session.RemotePeerId))
        {
            return;
        }

        Multiaddress remoteAddress = session.RemoteAddress;
        string address = remoteAddress.GetPeerId() is null
            ? $"{remoteAddress}/p2p/{peerId}"
            : remoteAddress.ToString();
        if (!IsQuicUdpAddress(address))
        {
            return;
        }
        AddPeer(peerId, address);
        PeersChanged?.Invoke(this, EventArgs.Empty);
    }

    private static bool IsQuicUdpAddress(string address) =>
        address.Contains("/udp/", StringComparison.Ordinal) &&
        address.Contains("/quic-v1/", StringComparison.Ordinal) &&
        !address.Contains("/tcp/", StringComparison.Ordinal);

    private bool IsKnownUnsupported(string peerId)
    {
        try
        {
            return IsKnownUnsupported(new PeerId(peerId));
        }
        catch (Exception)
        {
            // Une identité inconnue sera validée par une requête au protocole.
            return false;
        }
    }

    private bool IsKnownUnsupported(PeerId peerId)
    {
        if (!_peerStore.TryGetPeerInfo(peerId, out PeerMetadata? metadata) || metadata is null)
        {
            return false;
        }

        IReadOnlyList<string>? protocols = metadata.SupportedProtocols;
        return protocols is { Count: > 0 } &&
            !protocols.Contains(ProtocolId, StringComparer.Ordinal);
    }

    private void AddPeer(
        string peerId, string address, string? name = null, bool isReachable = false)
    {
        _peers.TryGetValue(address, out P2PPeer? existing);
        string? knownName = existing is not null && !string.IsNullOrWhiteSpace(existing.Name)
            ? existing.Name
            : _peers.Values
                .Where(peer => peer.PeerId == peerId && !string.IsNullOrWhiteSpace(peer.Name))
                .OrderByDescending(peer => peer.LastSeen)
                .Select(peer => peer.Name)
                .FirstOrDefault();
        string resolvedName = !string.IsNullOrWhiteSpace(name)
            ? name
            : knownName ?? string.Empty;

        if (existing is not null)
        {
            _peers[address] = existing with
            {
                Name = resolvedName,
                IsReachable = existing.IsReachable || isReachable,
                LastSeen = DateTimeOffset.UtcNow
            };
        }
        else
        {
            _peers[address] = new P2PPeer(peerId, address)
            {
                Name = resolvedName,
                IsReachable = isReachable
            };
        }

        if (string.IsNullOrWhiteSpace(resolvedName))
        {
            return;
        }

        // Une nouvelle adresse ne doit pas faire réapparaître un pair sans nom.
        foreach (KeyValuePair<string, P2PPeer> pair in _peers
            .Where(pair => pair.Value.PeerId == peerId && pair.Value.Name != resolvedName)
            .ToArray())
        {
            _peers[pair.Key] = pair.Value with { Name = resolvedName };
        }
    }

    private static bool ShouldRemovePeer(P2PPeer? peer, Exception exception)
    {
        if (exception is InvalidDataException or InvalidProtocolBufferException)
        {
            return true;
        }

        bool transientNetworkError = exception is IOException or OperationCanceledException or TimeoutException;
        return peer is null || string.IsNullOrWhiteSpace(peer.Name) || !transientNetworkError;
    }

    private void RemovePeer(P2PPeer peer) => RemovePeer(peer.PeerId, peer.Address);

    private void RemovePeer(string peerId, string address)
    {
        if (!_peers.TryGetValue(address, out P2PPeer? peer) ||
            !string.Equals(peer.PeerId, peerId, StringComparison.Ordinal))
        {
            return;
        }

        RemovePeer(address);
    }

    private void RemovePeer(string address)
    {
        if (_peers.TryRemove(address, out _))
        {
            PeersChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static string DefaultIdentityPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "BitRuisseau",
        "p2p-identity.bin");

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        await _lifecycleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            _disposed = true;
            if (_localPeer is not null)
            {
                _peerStore.OnNewPeer -= OnNewPeer;
                _localPeer.OnConnected -= OnConnected;
                if (_mdnsStarted)
                {
                    try
                    {
                        await _mdns.DisposeAsync().ConfigureAwait(false);
                    }
                    catch (Exception exception) when (IsNetworkException(exception))
                    {
                        LastError = exception.Message;
                    }
                    finally
                    {
                        _mdnsStarted = false;
                    }
                }

                try
                {
                    await _localPeer.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception exception) when (IsNetworkException(exception))
                {
                    // Une connexion déjà fermée fait partie de la libération normale.
                    LastError = exception.Message;
                }
                finally
                {
                    _localPeer = null;
                    _localPeerId = null;
                }
            }
        }
        finally
        {
            try
            {
                await _provider.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception exception) when (IsNetworkException(exception))
            {
                LastError = exception.Message;
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }
        _lifecycleGate.Dispose();
    }

    private static bool IsNetworkException(Exception exception) =>
        exception is IOException or OperationCanceledException or Libp2pException or ObjectDisposedException;
}
