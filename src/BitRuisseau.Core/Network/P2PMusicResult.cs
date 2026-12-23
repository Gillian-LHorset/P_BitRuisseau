namespace BitRuisseau.Core.Network;

/// <summary>Résultat de recherche en conservant le pair qui le fournit.</summary>
public sealed record P2PMusicResult(SharedMusic Music, P2PPeer Peer);
