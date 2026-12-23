namespace BitRuisseau.Core.Network;

/// <summary>Entrée locale du catalogue ; le chemin ne sort jamais du pair.</summary>
public sealed record MusicCatalogEntry(SharedMusic Music, string FilePath);
