using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

/// <summary>
/// Scan de la bibliothèque : 0, 1, 5 puis 100 musiques, extensions ignorées,
/// dossier absent ou vide (état vide de l'accueil).
/// </summary>
public class MusicLibraryScanTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly MusicLibrary _library = new(new BitRuisseau.Core.Services.TagLibMetadataReader());

    [Fact]
    public void Scan_DossierInexistant_RenvoieListeVide()
    {
        Assert.Empty(_library.Scan(new[] { Path.Combine(_temp.FullPath, "inexistant") }));
    }

    [Fact]
    public void Scan_DossierVide_RenvoieListeVide_EtatVide()
    {
        string folder = _temp.CreateSubDirectory("vide");

        Assert.Empty(_library.Scan(new[] { folder }));
    }

    [Fact]
    public void Scan_UneMusique_RenvoieUneSeuleLigne()
    {
        string folder = _temp.CreateSubDirectory("une");
        TestAudioFactory.CreateMp3(folder, "01 - Alone.mp3", title: "Alone", artist: "Ghost", year: "2015");

        IReadOnlyList<BitRuisseau.Core.Models.MusicItem> musics = _library.Scan(new[] { folder });

        BitRuisseau.Core.Models.MusicItem music = Assert.Single(musics);
        Assert.Equal("Alone", music.Title);
    }

    [Fact]
    public void Scan_CinqMusiques_RenvoieCinqLignesTrieesParTitre()
    {
        string folder = _temp.CreateSubDirectory("cinq");
        // Noms de fichiers volontairement dans le désordre par rapport aux titres.
        TestAudioFactory.CreateMp3(folder, "05 - pomme.mp3", title: "pomme");
        TestAudioFactory.CreateMp3(folder, "02 - Abricot.mp3", title: "Abricot");
        TestAudioFactory.CreateMp3(folder, "04 - BANANE.mp3", title: "BANANE");
        TestAudioFactory.CreateMp3(folder, "01 - cerise.mp3", title: "cerise");
        TestAudioFactory.CreateMp3(folder, "03 - Figue.mp3", title: "Figue");

        IReadOnlyList<BitRuisseau.Core.Models.MusicItem> musics = _library.Scan(new[] { folder });

        Assert.Equal(5, musics.Count);
        Assert.Equal(new[] { "Abricot", "BANANE", "cerise", "Figue", "pomme" },
                     musics.Select(music => music.Title));
    }

    [Fact]
    public void Scan_CentMusiques_ToutesPresentes_TrieesParTitre()
    {
        string folder = _temp.CreateSubDirectory("cent");
        for (int i = 1; i <= 100; i++)
        {
            // "Musique 1", "Musique 10", ... : le tri attendu est alphabétique, pas numérique.
            TestAudioFactory.CreateMp3(folder, $"piste {i:000}.mp3", title: $"Musique {i}");
        }

        IReadOnlyList<BitRuisseau.Core.Models.MusicItem> musics = _library.Scan(new[] { folder });

        // Toutes les musiques restent présentes (pas de pagination, pas de perte).
        Assert.Equal(100, musics.Count);
        Assert.Equal(100, musics.Select(music => music.Title).Distinct().Count());
        // Les 13 premières lignes visibles sont bien les 13 premiers titres triés.
        List<string> expectedFirst13 = musics.Select(music => music.Title)
                                             .OrderBy(title => title, StringComparer.OrdinalIgnoreCase)
                                             .Take(13)
                                             .ToList();
        Assert.Equal(expectedFirst13, musics.Take(13).Select(music => music.Title));
    }

    [Fact]
    public void Scan_IgnoreLesFichiersNonAudio()
    {
        string folder = _temp.CreateSubDirectory("melange");
        TestAudioFactory.CreateMp3(folder, "musique.mp3", title: "Musique");
        TestAudioFactory.CreateTextFile(folder, "notes.txt");
        TestAudioFactory.CreateCorruptFile(folder, "image.jpg");

        BitRuisseau.Core.Models.MusicItem music = Assert.Single(_library.Scan(new[] { folder }));
        Assert.Equal("Musique", music.Title);
    }

    [Fact]
    public void Scan_PlusieursDossiers_CumuleLesMusiques()
    {
        string folderA = _temp.CreateSubDirectory("dossierA");
        string folderB = _temp.CreateSubDirectory("dossierB");
        TestAudioFactory.CreateMp3(folderA, "a.mp3", title: "Zebra");
        TestAudioFactory.CreateMp3(folderB, "b.mp3", title: "Yack");

        IReadOnlyList<BitRuisseau.Core.Models.MusicItem> musics = _library.Scan(new[] { folderA, folderB });

        Assert.Equal(new[] { "Yack", "Zebra" }, musics.Select(music => music.Title));
    }

    public void Dispose() => _temp.Dispose();
}
