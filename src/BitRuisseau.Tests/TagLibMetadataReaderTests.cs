using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

/// <summary>
/// Extraction des métadonnées depuis les tags (ID3 pour le MP3, Vorbis pour
/// le FLAC) et gestion des cas sans tag, corrompus ou illisibles : pas de crash.
/// </summary>
public class TagLibMetadataReaderTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly TagLibMetadataReader _reader = new();

    [Fact]
    public void Read_Mp3AvecTags_ExtraitTitreArtisteAnneeDuree()
    {
        string path = TestAudioFactory.CreateMp3(_temp.FullPath, "da-funk.mp3",
            title: "Da Funk", artist: "Daft Punk", year: "1997");

        BitRuisseau.Core.Models.MusicItem music = _reader.Read(path);

        Assert.Equal("Da Funk", music.Title);
        Assert.Equal("Daft Punk", music.Artist);
        Assert.Equal("1997", music.Year);
        Assert.True(music.Duration > TimeSpan.Zero, "la durée doit être lue depuis le fichier");
        Assert.True(music.SizeBytes > 0);
        Assert.False(string.IsNullOrEmpty(music.DurationText));
        Assert.False(string.IsNullOrEmpty(music.SizeText));
    }

    [Fact]
    public void Read_Mp3SansTags_ChampsVides_SansCrash()
    {
        string path = TestAudioFactory.CreateMp3(_temp.FullPath, "sans-tags.mp3");

        BitRuisseau.Core.Models.MusicItem music = _reader.Read(path);

        Assert.Equal(string.Empty, music.Artist);
        Assert.Equal(string.Empty, music.Year);
        // Sans titre dans les tags, on affiche le nom du fichier pour rester identifiable.
        Assert.Equal("sans-tags", music.Title);
    }

    [Fact]
    public void Read_FichierCorrompu_EntreeDegradee_SansCrash()
    {
        string path = TestAudioFactory.CreateCorruptFile(_temp.FullPath, "corrompu.mp3");

        BitRuisseau.Core.Models.MusicItem music = _reader.Read(path);

        Assert.Equal("corrompu", music.Title);
        Assert.Equal(string.Empty, music.Artist);
        Assert.Equal(string.Empty, music.Year);
        Assert.Equal(string.Empty, music.DurationText);
    }

    [Fact]
    public void Read_FlacAvecCommentaireVorbis_ExtraitArtisteEtAnnee()
    {
        string path = TestAudioFactory.CreateFlac(_temp.FullPath, "velvet.flac",
            title: "Velvet", artist: "The Big Organ", year: "2004");

        BitRuisseau.Core.Models.MusicItem music = _reader.Read(path);

        Assert.Equal("Velvet", music.Title);
        Assert.Equal("The Big Organ", music.Artist);
        Assert.Equal("2004", music.Year);
    }

    [Fact]
    public void Read_FlacSansTags_ChampsVides_SansCrash()
    {
        string path = TestAudioFactory.CreateFlac(_temp.FullPath, "bruit.flac");

        BitRuisseau.Core.Models.MusicItem music = _reader.Read(path);

        Assert.Equal(string.Empty, music.Artist);
        Assert.Equal(string.Empty, music.Year);
    }

    public void Dispose() => _temp.Dispose();
}
