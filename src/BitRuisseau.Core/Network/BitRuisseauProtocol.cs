using Google.Protobuf;
using Nethermind.Libp2p.Core;
using Nethermind.Libp2p.Core.Exceptions;
using ProtoRequest = BitRuisseau.Core.Network.Proto.Request;
using ProtoResponse = BitRuisseau.Core.Network.Proto.Response;

namespace BitRuisseau.Core.Network;

/// <summary>
/// Protocole BitRuisseau : Protobuf binaire brut jusqu'à EOF, sans préfixe de taille.
/// Une requête est limitée à 1 Mio et une réponse à 10 Mio.
/// </summary>
public sealed class BitRuisseauProtocol : ISessionProtocol<ProtoRequest, ProtoResponse>
{
    public const string ProtocolId = "/bitruisseau/1.0.0";
    public const int MaxRequestBytes = 1024 * 1024;
    public const int MaxResponseBytes = 10 * 1024 * 1024;

    private readonly MusicProtocolHandler _handler;

    public BitRuisseauProtocol(MusicProtocolHandler handler)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    public string Id => ProtocolId;

    public async Task ListenAsync(IChannel downChannel, ISessionContext context)
    {
        try
        {
            CancellationToken token = GetToken(downChannel, context);
            byte[] requestBytes = await ReadToEndAsync(downChannel, MaxRequestBytes, token).ConfigureAwait(false);
            ProtoRequest request = ProtoRequest.Parser.ParseFrom(requestBytes);
            ProtoResponse response = await _handler.HandleAsync(request, token).ConfigureAwait(false);
            byte[] responseBytes = response.ToByteArray();
            if (responseBytes.Length > MaxResponseBytes)
            {
                throw new InvalidDataException("La réponse Protobuf dépasse 10 Mio.");
            }

            await WriteAsync(downChannel, responseBytes, token).ConfigureAwait(false);
            await WriteEofAsync(downChannel, token).ConfigureAwait(false);
            await downChannel.CloseAsync().ConfigureAwait(false);
        }
        catch (Exception exception) when (IsNetworkException(exception))
        {
            // Une déconnexion, une annulation ou un flux invalide ne doit jamais
            // remonter sur le thread réseau de libp2p.
        }
    }

    public async Task<ProtoResponse> DialAsync(
        IChannel downChannel, ISessionContext context, ProtoRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        CancellationToken token = GetToken(downChannel, context);
        byte[] requestBytes = request.ToByteArray();
        if (requestBytes.Length > MaxRequestBytes)
        {
            throw new InvalidDataException("La requête Protobuf dépasse 1 Mio.");
        }

        try
        {
            await WriteAsync(downChannel, requestBytes, token).ConfigureAwait(false);
            await WriteEofAsync(downChannel, token).ConfigureAwait(false);
            byte[] responseBytes = await ReadToEndAsync(downChannel, MaxResponseBytes, token).ConfigureAwait(false);
            return ProtoResponse.Parser.ParseFrom(responseBytes);
        }
        catch (Libp2pException exception)
        {
            throw new IOException("La communication avec le pair a été interrompue.", exception);
        }
    }

    private static bool IsNetworkException(Exception exception) =>
        exception is IOException or OperationCanceledException or Libp2pException or InvalidDataException;

    private static CancellationToken GetToken(IChannel channel, ISessionContext? context) =>
        context?.UpgradeOptions?.CancellationToken ?? channel.CancellationToken;

    private static async Task<byte[]> ReadToEndAsync(
        IChannel channel, int maximumBytes, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using ReadResult read = await channel.ReadAsync(
                0, ReadBlockingMode.WaitAny, cancellationToken).ConfigureAwait(false);

            if (read.Result == IOResult.Ended)
            {
                return buffer.ToArray();
            }
            if (read.Result == IOResult.Cancelled)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException(cancellationToken);
                }
                throw new IOException("La lecture du canal a été annulée.");
            }
            if (read.Result != IOResult.Ok)
            {
                throw new IOException($"La lecture du canal a échoué : {read.Result}.");
            }
            if (read.Length == 0)
            {
                continue;
            }
            if (buffer.Length + read.Length > maximumBytes)
            {
                throw new InvalidDataException($"Le message dépasse la limite de {maximumBytes} octets.");
            }
            buffer.Write(read.Data.Span);
        }
    }

    private static async Task WriteAsync(
        IChannel channel, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        IOResult result = await channel.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        if (result != IOResult.Ok)
        {
            throw new IOException($"L'écriture du canal a échoué : {result}.");
        }
    }

    private static async Task WriteEofAsync(IChannel channel, CancellationToken cancellationToken)
    {
        IOResult result = await channel.WriteEofAsync(cancellationToken).ConfigureAwait(false);
        if (result != IOResult.Ok && result != IOResult.Ended)
        {
            throw new IOException($"La fermeture en écriture a échoué : {result}.");
        }
    }
}
