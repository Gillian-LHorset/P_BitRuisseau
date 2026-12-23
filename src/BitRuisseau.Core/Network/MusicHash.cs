namespace BitRuisseau.Core.Network;

/// <summary>Validation et normalisation des empreintes BLAKE3 du protocole.</summary>
public static class MusicHash
{
    public static string Normalize(string? hash)
    {
        if (string.IsNullOrWhiteSpace(hash))
        {
            throw new InvalidDataException("L'empreinte BLAKE3 est obligatoire.");
        }

        string value = hash.Trim();
        if (value.Length != 64 || value.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new InvalidDataException("Une empreinte BLAKE3 doit contenir 64 caractères hexadécimaux.");
        }

        return value.ToLowerInvariant();
    }
}
