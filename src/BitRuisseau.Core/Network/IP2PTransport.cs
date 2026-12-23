using ProtoRequest = BitRuisseau.Core.Network.Proto.Request;
using ProtoResponse = BitRuisseau.Core.Network.Proto.Response;

namespace BitRuisseau.Core.Network;

/// <summary>Envoie une requête Protobuf à un pair et attend sa réponse.</summary>
public interface IP2PTransport
{
    Task<ProtoResponse> SendAsync(
        string peerAddress, ProtoRequest request, CancellationToken cancellationToken = default);
}
