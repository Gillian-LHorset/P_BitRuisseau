using System.Windows.Input;
using BitRuisseau.Core;
using BitRuisseau.ViewModels;
using Xunit;

namespace BitRuisseau.Tests;

/// <summary>
/// Affichage de la musique en cours : surlignage de sa ligne dans la liste,
/// bandeau « Titre — Artiste » et barre de progression au-dessus du player.
/// </summary>
public class MainViewModelNowPlayingTests : IDisposable
{
    private readonly TempDirectory _store = new();
    private readonly FolderRepository _repository;
    private readonly FakeAudioPlayer _player = new();
    private readonly MainViewModel _viewModel;

    public MainViewModelNowPlayingTests()
    {
        _repository = new FolderRepository(_store.FullPath);
        string folder = _store.CreateSubDirectory("musique");
        TestAudioFactory.CreateMp3(folder, "a.mp3", title: "Alpha", artist: "Auteur A");
        TestAudioFactory.CreateMp3(folder, "b.mp3", title: "Bravo");
        _repository.Add(folder);
        _viewModel = new MainViewModel(_repository, audioPlayer: _player);
    }

    [Fact]
    public void Demarrage_SansLecture_AucuneLigneSurlignee_NiBandeau()
    {
        Assert.All(_viewModel.Musics, row => Assert.False(row.IsCurrent));
        Assert.Equal(string.Empty, _viewModel.CurrentTrackText);
        Assert.Equal(0, _viewModel.PositionRatio);
    }

    [Fact]
    public void DoubleClic_SeuleLaLigneJoueeEstSurlignee()
    {
        ((ICommand)_viewModel.PlayMusicCommand).Execute(_viewModel.Musics[0]);

        Assert.True(_viewModel.Musics[0].IsCurrent);
        Assert.False(_viewModel.Musics[1].IsCurrent);
    }

    [Fact]
    public void Suivant_LeSurlignageSuitLaLecture()
    {
        ((ICommand)_viewModel.PlayMusicCommand).Execute(_viewModel.Musics[0]);
        ((ICommand)_viewModel.NextCommand).Execute(null);

        Assert.False(_viewModel.Musics[0].IsCurrent);
        Assert.True(_viewModel.Musics[1].IsCurrent);
        Assert.Equal("Bravo", _viewModel.CurrentTrackText);
    }

    [Fact]
    public void Refresh_MusiqueCouranteSupprimee_LeSurlignageEtLeBandeauSontReinitialises()
    {
        ((ICommand)_viewModel.PlayMusicCommand).Execute(_viewModel.Musics[0]);
        File.Delete(_viewModel.Musics[0].Music.FilePath); // suppression via l'explorateur

        _viewModel.RefreshLibrary();

        Assert.All(_viewModel.Musics, row => Assert.False(row.IsCurrent));
        Assert.Equal(string.Empty, _viewModel.CurrentTrackText);
    }

    [Fact]
    public void Refresh_MusiqueCouranteEncorePresente_LeSurlignageEstConserve()
    {
        ((ICommand)_viewModel.PlayMusicCommand).Execute(_viewModel.Musics[0]);

        // Changement de bibliothèque sans suppression : la ligne en lecture
        // reste surlignée et le bandeau affiche toujours la piste.
        _viewModel.RefreshLibrary();

        Assert.True(_viewModel.Musics[0].IsCurrent);
        Assert.Equal("Alpha — Auteur A", _viewModel.CurrentTrackText);
    }

    [Fact]
    public void CurrentTrackText_AfficheTitreEtArtiste()
    {
        ((ICommand)_viewModel.PlayMusicCommand).Execute(_viewModel.Musics[0]);

        Assert.Equal("Alpha — Auteur A", _viewModel.CurrentTrackText);
    }

    [Fact]
    public void CurrentTrackText_SansArtiste_NAfficheQueLeTitre()
    {
        ((ICommand)_viewModel.PlayMusicCommand).Execute(_viewModel.Musics[1]);

        Assert.Equal("Bravo", _viewModel.CurrentTrackText);
    }

    [Fact]
    public void UpdateProgress_CalculeRatioEtTempsAffiche()
    {
        ((ICommand)_viewModel.PlayMusicCommand).Execute(_viewModel.Musics[0]);
        _player.Duration = TimeSpan.FromSeconds(200); // 3:20
        _player.Position = TimeSpan.FromSeconds(50);  // 0:50

        _viewModel.UpdateProgress();

        Assert.Equal(0.25, _viewModel.PositionRatio, precision: 3);
        Assert.Equal("0:50 / 3:20", _viewModel.PlaybackTimeText);
    }

    [Fact]
    public void UpdateProgress_PositionAuDelaDeLaDuree_RatioPlafonneAUn()
    {
        ((ICommand)_viewModel.PlayMusicCommand).Execute(_viewModel.Musics[0]);
        _player.Duration = TimeSpan.FromSeconds(100);
        _player.Position = TimeSpan.FromSeconds(150);

        _viewModel.UpdateProgress();

        Assert.Equal(1, _viewModel.PositionRatio);
    }

    [Fact]
    public void UpdateProgress_DureeInconnue_SeReplieSurLesMetadonnees()
    {
        ((ICommand)_viewModel.PlayMusicCommand).Execute(_viewModel.Musics[0]);
        _player.Duration = TimeSpan.Zero; // lecteur muet : on retombe sur la durée des tags

        _viewModel.UpdateProgress();

        Assert.True(_viewModel.PlaybackDuration > TimeSpan.Zero);
        Assert.InRange(_viewModel.PositionRatio, 0, 1);
    }

    [Fact]
    public void UpdateProgress_AucuneLecture_RatioZero_EtTempsVide()
    {
        _viewModel.UpdateProgress();

        Assert.Equal(0, _viewModel.PositionRatio);
        // Durée et position inconnues : MusicFormatting renvoie une chaîne vide.
        Assert.Equal(" / ", _viewModel.PlaybackTimeText);
    }

    public void Dispose() => _store.Dispose();
}
