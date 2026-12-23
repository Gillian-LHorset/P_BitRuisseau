using BitRuisseau.Core.Network.Proto;

namespace BitRuisseau.Core.Network;

/// <summary>Conversions entre le modèle local et le schéma Protobuf.</summary>
public static class MusicProtoMapper
{
    public static Song ToProto(SharedMusic music)
    {
        ArgumentNullException.ThrowIfNull(music);
        return new Song
        {
            Hash = MusicHash.Normalize(music.Hash),
            Title = music.Title,
            Artist = music.Artist,
            Album = music.Album,
            LengthSecs = music.LengthSecs,
            FileName = music.FileName,
            SizeBytes = music.SizeBytes
        };
    }

    public static SharedMusic ToSharedMusic(Song song)
    {
        ArgumentNullException.ThrowIfNull(song);
        return new SharedMusic(
            MusicHash.Normalize(song.Hash),
            song.Title,
            song.Artist,
            song.Album,
            song.LengthSecs,
            song.FileName,
            song.SizeBytes);
    }
}
