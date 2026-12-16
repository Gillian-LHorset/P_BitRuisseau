using System.IO;
using System.Text;

namespace BitRuisseau.Tests;

/// <summary>
/// Fabrique de fichiers audio de test, écrits octet par octet :
///  - MP3 avec ou sans tag ID3v2.3 (titres, artiste, année) + trames MPEG muettes ;
///  - FLAC avec commentaire Vorbis (artiste via ARTIST, année via DATE) ;
///  - fichier corrompu (octets quelconques).
/// </summary>
public static class TestAudioFactory
{
    /// <summary>Écrit un MP3 (avec tag si des métadonnées sont fournies) et renvoie son chemin.</summary>
    public static string CreateMp3(string directory, string fileName,
        string? title = null, string? artist = null, string? year = null, int frames = 50)
    {
        string path = Path.Combine(directory, fileName);
        using var stream = new FileStream(path, FileMode.Create);

        if (title is not null || artist is not null || year is not null)
        {
            var framesToWrite = new List<(string Id, string Value)>();
            if (title is not null) framesToWrite.Add(("TIT2", title));
            if (artist is not null) framesToWrite.Add(("TPE1", artist));
            if (year is not null) framesToWrite.Add(("TYER", year));
            WriteId3v2_3Tag(stream, framesToWrite);
        }

        // Trames MPEG-1 Layer III muettes : 128 kbps, 44,1 kHz, 417 octets chacune.
        byte[] frame = new byte[417];
        frame[0] = 0xFF;
        frame[1] = 0xFB;
        frame[2] = 0x90;
        for (int i = 0; i < frames; i++)
        {
            stream.Write(frame);
        }

        return path;
    }

    /// <summary>Écrit un FLAC minimal (STREAMINFO + commentaire Vorbis) et renvoie son chemin.</summary>
    public static string CreateFlac(string directory, string fileName,
        string? title = null, string? artist = null, string? year = null)
    {
        string path = Path.Combine(directory, fileName);
        using var stream = new FileStream(path, FileMode.Create);
        stream.Write("fLaC"u8);

        // Bloc STREAMINFO (type 0, 34 octets) : 44,1 kHz, 2 canaux, 1 s d'audio.
        byte[] streamInfo = new byte[34];
        streamInfo[0] = 0x10; // taille de bloc minimale = 4096
        streamInfo[2] = 0x10; // taille de bloc maximale = 4096
        // 20 bits taux d'échantillonnage, 3 bits canaux - 1, 5 bits bpp - 1, 36 bits échantillons :
        ulong packed = (44100UL << 44) | (1UL << 41) | (15UL << 36) | 44100UL;
        for (int i = 0; i < 8; i++)
        {
            streamInfo[10 + i] = (byte)(packed >> (56 - 8 * i));
        }
        WriteMetadataBlock(stream, blockType: 0, isLast: false, streamInfo);

        WriteMetadataBlock(stream, blockType: 4, isLast: true, BuildVorbisComment(title, artist, year));
        return path;
    }

    /// <summary>Écrit un fichier « audio » corrompu (octets quelconques).</summary>
    public static string CreateCorruptFile(string directory, string fileName)
    {
        string path = Path.Combine(directory, fileName);
        File.WriteAllBytes(path, new byte[] { 0x12, 0x34, 0xAB, 0xCD, 0x00, 0xFF, 0x10, 0x20 });
        return path;
    }

    /// <summary>Écrit un fichier non audio (ignoré par le scan).</summary>
    public static string CreateTextFile(string directory, string fileName)
    {
        string path = Path.Combine(directory, fileName);
        File.WriteAllText(path, "ce n'est pas de la musique");
        return path;
    }

    // ---------- implantation des conteneurs ----------

    /// <summary>Tag ID3v2.3 : frames texte ISO-8859-1 (tailles big-endian simples en v2.3).</summary>
    private static void WriteId3v2_3Tag(Stream stream, List<(string Id, string Value)> frames)
    {
        var body = new MemoryStream();
        foreach ((string id, string value) in frames)
        {
            body.Write(Encoding.ASCII.GetBytes(id));
            int size = Encoding.Latin1.GetByteCount(value) + 1; // + octet d'encodage
            body.Write(new[] { (byte)(size >> 24), (byte)(size >> 16), (byte)(size >> 8), (byte)size });
            body.Write(new byte[] { 0, 0 }); // drapeaux
            body.Write(new byte[] { 0 });    // encodage ISO-8859-1
            body.Write(Encoding.Latin1.GetBytes(value));
        }

        // Le padding laisse de la place pour d'éventuelles réécritures de tags.
        int totalSize = (int)body.Length + 512;
        stream.Write("ID3"u8);
        stream.Write(new byte[] { 3, 0, 0 }); // version 2.3, sans drapeau
        // Taille syncsafe (4 x 7 bits) :
        stream.Write(new[]
        {
            (byte)((totalSize >> 21) & 0x7F),
            (byte)((totalSize >> 14) & 0x7F),
            (byte)((totalSize >> 7) & 0x7F),
            (byte)(totalSize & 0x7F)
        });
        body.Position = 0;
        body.CopyTo(stream);
        stream.Write(new byte[512]);
    }

    /// <summary>Bloc de métadonnées FLAC : 1 octet type/dernier + 3 octets taille + contenu.</summary>
    private static void WriteMetadataBlock(Stream stream, byte blockType, bool isLast, byte[] content)
    {
        int length = content.Length;
        stream.Write(new[] { (byte)((isLast ? 0x80 : 0x00) | blockType), (byte)(length >> 16), (byte)(length >> 8), (byte)length });
        stream.Write(content);
    }

    /// <summary>Commentaire Vorbis : vendeur + commentaires « CLE=valeur » en UTF-8.</summary>
    private static byte[] BuildVorbisComment(string? title, string? artist, string? year)
    {
        var comments = new List<string>();
        if (title is not null) comments.Add("TITLE=" + title);
        if (artist is not null) comments.Add("ARTIST=" + artist);
        if (year is not null) comments.Add("DATE=" + year);

        using var body = new MemoryStream();
        byte[] vendor = Encoding.UTF8.GetBytes("bitruisseau-tests");
        body.Write(BitConverter.GetBytes(vendor.Length));
        body.Write(vendor);
        body.Write(BitConverter.GetBytes(comments.Count));
        foreach (string comment in comments)
        {
            byte[] encoded = Encoding.UTF8.GetBytes(comment);
            body.Write(BitConverter.GetBytes(encoded.Length));
            body.Write(encoded);
        }
        return body.ToArray();
    }
}
