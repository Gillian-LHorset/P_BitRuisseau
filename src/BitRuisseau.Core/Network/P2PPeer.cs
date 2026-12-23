namespace BitRuisseau.Core.Network;

/// <summary>Adresse d'un pair découvert sur le réseau local.</summary>
public sealed record P2PPeer(string PeerId, string Address)
{
    public DateTimeOffset LastSeen { get; init; } = DateTimeOffset.UtcNow;
}
