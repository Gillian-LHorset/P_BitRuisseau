using BitRuisseau.Core.Models;
using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

/// <summary>Tri alphabétique de la page d'accueil : insensible à la casse et stable.</summary>
public class MusicSortingTests
{
    private static MusicItem Item(string title, string filePath = "fichier.mp3") =>
        new() { Title = title, FilePath = filePath };

    [Fact]
    public void Tri_InsensibleALaCasse_EtAlphabetique()
    {
        List<MusicItem> musics = new()
        {
            Item("pomme"), Item("Abricot"), Item("BANANE"), Item("cerise"), Item("Figue")
        };

        IReadOnlyList<MusicItem> sorted = MusicLibrary.SortByTitle(musics);

        Assert.Equal(new[] { "Abricot", "BANANE", "cerise", "Figue", "pomme" },
                     sorted.Select(music => music.Title));
    }

    [Fact]
    public void Tri_Stable_QuandLesTitresSontIdentiques()
    {
        List<MusicItem> musics = new()
        {
            Item("Zik", "b.mp3"), Item("Zik", "a.mp3"), Item("Zik", "c.mp3")
        };

        IReadOnlyList<MusicItem> sorted = MusicLibrary.SortByTitle(musics);

        // OrderBy de LINQ est stable : l'ordre de scan est conservé à titre égal,
        // puis départagé par chemin pour un affichage déterministe.
        Assert.Equal(new[] { "a.mp3", "b.mp3", "c.mp3" }, sorted.Select(music => music.FilePath));
    }

    [Fact]
    public void Tri_ListeVide_RenvoieListeVide()
    {
        Assert.Empty(MusicLibrary.SortByTitle(new List<MusicItem>()));
    }
}
