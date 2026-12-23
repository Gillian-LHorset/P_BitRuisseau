namespace BitRuisseau.Core.Network;

/// <summary>Métadonnées d'une musique exposées aux pairs libp2p.</summary>
public sealed record SharedMusic(
    string Hash,
    string Title,
    string Artist,
    string Album,
    ulong LengthSecs,
    string FileName,
    ulong SizeBytes);
