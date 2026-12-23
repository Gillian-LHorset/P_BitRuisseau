namespace BitRuisseau.Core.Network;

/// <summary>Adresse d'un pair découvert sur le réseau local.</summary>
public sealed record P2PPeer(string PeerId, string Address)
{
    public string Name { get; init; } = string.Empty;
    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? PeerId : Name;
    public bool IsReachable { get; init; }
    public DateTimeOffset LastSeen { get; init; } = DateTimeOffset.UtcNow;
}
