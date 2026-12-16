using BitRuisseau.Core;
using BitRuisseau.ViewModels;
using Xunit;

namespace BitRuisseau.Tests;

/// <summary>
/// État de la page d'accueil vue par le MainViewModel : état vide tant
/// qu'aucun dossier (ou aucun fichier audio) n'est répertorié, liste
/// remplie après ajout et rafraîchissement.
/// </summary>
public class MainViewModelTests : IDisposable
{
    private readonly TempDirectory _store = new();
    private readonly FolderRepository _repository;
    private readonly MainViewModel _viewModel;

    public MainViewModelTests()
    {
        _repository = new FolderRepository(_store.FullPath);
        _viewModel = new MainViewModel(_repository);
    }

    [Fact]
    public void Demarrage_SansDossier_EtatVide_MaisAccueilAccessible()
    {
        Assert.Empty(_viewModel.Musics);
        Assert.True(_viewModel.HasNoMusics);
    }

    [Fact]
    public void Demarrage_AvecDossierPersiste_ListeChargee()
    {
        string folder = _store.CreateSubDirectory("musique");
        TestAudioFactory.CreateMp3(folder, "piste.mp3", title: "Persistée");
        Assert.True(_repository.Add(folder));

        // Nouvelle instance : simule le redémarrage de l'application.
        var restarted = new MainViewModel(new FolderRepository(_store.FullPath));

        BitRuisseau.Core.Models.MusicItem music = Assert.Single(restarted.Musics).Music;
        Assert.Equal("Persistée", music.Title);
        Assert.False(restarted.HasNoMusics);
    }

    [Fact]
    public void Refresh_ApresAjoutDossier_AfficheLaMusique()
    {
        string folder = _store.CreateSubDirectory("ajout");
        TestAudioFactory.CreateMp3(folder, "ajoutee.mp3", title: "Ajoutée");
        _repository.Add(folder);

        _viewModel.RefreshLibrary();

        Assert.Single(_viewModel.Musics);
        Assert.False(_viewModel.HasNoMusics);
    }

    [Fact]
    public void Refresh_AvecDossierVide_EtatVideConserv()
    {
        string folder = _store.CreateSubDirectory("sans-musique");
        _repository.Add(folder);

        _viewModel.RefreshLibrary();

        Assert.Empty(_viewModel.Musics);
        Assert.True(_viewModel.HasNoMusics);
    }

    [Fact]
    public void Refresh_AvecMusiqueDansSousDossier_AfficheLaMusique()
    {
        // US « home-1_music » : sous-dossier contenant la musique.
        string folder = _store.CreateSubDirectory("avec-sous-dossier");
        string subFolder = Directory.CreateDirectory(Path.Combine(folder, "albums")).FullName;
        TestAudioFactory.CreateMp3(subFolder, "piste.mp3", title: "En Profondeur");
        _repository.Add(folder);

        _viewModel.RefreshLibrary();

        BitRuisseau.Core.Models.MusicItem music = Assert.Single(_viewModel.Musics).Music;
        Assert.Equal("En Profondeur", music.Title);
        Assert.False(_viewModel.HasNoMusics);
    }

    [Fact]
    public void Refresh_CinqMusiques_ListeTrieePresente()
    {
        string folder = _store.CreateSubDirectory("cinq");
        TestAudioFactory.CreateMp3(folder, "e.mp3", title: "Echo");
        TestAudioFactory.CreateMp3(folder, "a.mp3", title: "Alpha");
        TestAudioFactory.CreateMp3(folder, "c.mp3", title: "Charlie");
        TestAudioFactory.CreateMp3(folder, "b.mp3", title: "bravo");
        TestAudioFactory.CreateMp3(folder, "d.mp3", title: "Delta");
        _repository.Add(folder);

        _viewModel.RefreshLibrary();

        Assert.Equal(new[] { "Alpha", "bravo", "Charlie", "Delta", "Echo" },
                     _viewModel.Musics.Select(row => row.Music.Title));
    }

    [Fact]
    public void Refresh_ApresSuppressionDuDossier_ListeVidee()
    {
        string folder = _store.CreateSubDirectory("a-supprimer");
        TestAudioFactory.CreateMp3(folder, "piste.mp3", title: "Temporaire");
        _repository.Add(folder);
        _viewModel.RefreshLibrary();
        Assert.Single(_viewModel.Musics);

        BitRuisseau.Core.Models.MusicFolder added = Assert.Single(_repository.Folders);
        _repository.Remove(added);
        _viewModel.RefreshLibrary();

        Assert.Empty(_viewModel.Musics);
        Assert.True(_viewModel.HasNoMusics);
    }

    public void Dispose() => _store.Dispose();
}
