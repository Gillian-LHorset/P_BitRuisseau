using System.Windows.Input;
using BitRuisseau.Core;
using BitRuisseau.ViewModels;
using Xunit;

namespace BitRuisseau.Tests;

/// <summary>
/// Lecture des musiques pilotée par le MainViewModel : démarrage, pause,
/// reprise, précédent/suivant avec rebouclage, enchaînement automatique en
/// fin de piste, arrêt au rafraîchissement. Le lecteur est un faux : aucun
/// son n'est réellement produit.
/// </summary>
public class MainViewModelPlaybackTests : IDisposable
{
    private readonly TempDirectory _store = new();
    private readonly FolderRepository _repository;
    private readonly FakeAudioPlayer _player = new();
    private readonly MainViewModel _viewModel;

    public MainViewModelPlaybackTests()
    {
        _repository = new FolderRepository(_store.FullPath);
        string folder = _store.CreateSubDirectory("musique");
        TestAudioFactory.CreateMp3(folder, "a.mp3", title: "Alpha");
        TestAudioFactory.CreateMp3(folder, "b.mp3", title: "Bravo");
        TestAudioFactory.CreateMp3(folder, "c.mp3", title: "Charlie");
        _repository.Add(folder);
        _viewModel = new MainViewModel(_repository, audioPlayer: _player);
    }

    [Fact]
    public void PlayPause_SansPisteEnCours_LanceLaPremiereMusique()
    {
        ((ICommand)_viewModel.PlayPauseCommand).Execute(null);

        Assert.Single(_player.PlayedPaths);
        Assert.EndsWith("a.mp3", _player.PlayedPaths[0]);
        Assert.Equal(_viewModel.Musics[0].Music, _viewModel.CurrentMusic);
        Assert.True(_player.IsPlaying);
        Assert.Equal("\uE769", _viewModel.PlayPauseGlyph);
    }

    [Fact]
    public void PlayPause_BasculePausePuisReprise()
    {
        ICommand command = _viewModel.PlayPauseCommand;
        command.Execute(null); // lecture
        command.Execute(null); // pause

        Assert.Equal(1, _player.PauseCalls);
        Assert.Equal("\uE768", _viewModel.PlayPauseGlyph);

        command.Execute(null); // reprise

        Assert.Equal(1, _player.ResumeCalls);
        Assert.True(_player.IsPlaying);
        // Une seule piste chargée en tout : pause et reprise ne rechargent pas le fichier.
        Assert.Single(_player.PlayedPaths);
    }

    [Fact]
    public void PlayPause_ListeVide_NeFaitRien()
    {
        // Magasin vierge : aucun dossier répertorié, donc aucune musique.
        using var emptyStore = new TempDirectory();
        var viewModel = new MainViewModel(new FolderRepository(emptyStore.FullPath), audioPlayer: _player);

        ((ICommand)viewModel.PlayPauseCommand).Execute(null);

        Assert.Empty(_player.PlayedPaths);
        Assert.False(viewModel.PlayPauseCommand.CanExecute(null));
        Assert.False(viewModel.NextCommand.CanExecute(null));
        Assert.False(viewModel.PreviousCommand.CanExecute(null));
    }

    [Fact]
    public void DoubleClic_JoueLaMusiqueCliquee()
    {
        ((ICommand)_viewModel.PlayMusicCommand).Execute(_viewModel.Musics[2]);

        Assert.EndsWith("c.mp3", Assert.Single(_player.PlayedPaths));
        Assert.Equal(_viewModel.Musics[2].Music, _viewModel.CurrentMusic);
    }

    [Fact]
    public void Suivant_EnchaineEtReboucle()
    {
        ICommand next = _viewModel.NextCommand;
        next.Execute(null);            // Alpha
        next.Execute(null);            // Bravo
        next.Execute(null);            // Charlie
        next.Execute(null);            // reboucle sur Alpha

        Assert.Equal(4, _player.PlayedPaths.Count);
        Assert.EndsWith("a.mp3", _player.PlayedPaths[^1]);
    }

    [Fact]
    public void Precedent_SansPisteEnCours_DemarreLaDerniere()
    {
        ((ICommand)_viewModel.PreviousCommand).Execute(null);

        Assert.EndsWith("c.mp3", Assert.Single(_player.PlayedPaths));
    }

    [Fact]
    public void FinDePiste_LanceAutomatiquementLaSuivante()
    {
        ((ICommand)_viewModel.PlayPauseCommand).Execute(null); // Alpha
        _player.RaiseEnded();

        Assert.Equal(2, _player.PlayedPaths.Count);
        Assert.EndsWith("b.mp3", _player.PlayedPaths[^1]);
        Assert.Equal(_viewModel.Musics[1].Music, _viewModel.CurrentMusic);
    }

    [Fact]
    public void FinDeDernierePiste_ReboucleSurLaPremiere()
    {
        ((ICommand)_viewModel.PlayMusicCommand).Execute(_viewModel.Musics[2].Music); // Charlie
        _player.RaiseEnded();

        Assert.Equal(2, _player.PlayedPaths.Count);
        Assert.EndsWith("a.mp3", _player.PlayedPaths[^1]);
    }

    [Fact]
    public void Refresh_MusiqueCouranteEncorePresente_LaLectureContinue()
    {
        ((ICommand)_viewModel.PlayPauseCommand).Execute(null); // Alpha
        int playCountBeforeRefresh = _player.PlayedPaths.Count;

        // Un simple changement de bibliothèque (ajout de fichier ailleurs, par
        // exemple) ne doit pas interrompre la musique en cours.
        _viewModel.RefreshLibrary();

        Assert.Equal(playCountBeforeRefresh, _player.PlayedPaths.Count);
        Assert.Equal(0, _player.StopCalls - 1); // seul l'arrêt initial du constructeur
        Assert.True(_player.IsPlaying);
        Assert.Equal(_viewModel.Musics[0].Music, _viewModel.CurrentMusic);
        Assert.True(_viewModel.Musics[0].IsCurrent, "la ligne de la musique en cours reste surlignée");
    }

    [Fact]
    public void Refresh_MusiqueCouranteSupprimee_LaLectureEstArretee()
    {
        ((ICommand)_viewModel.PlayPauseCommand).Execute(null); // Alpha
        File.Delete(((BitRuisseau.Core.Models.MusicItem)_viewModel.CurrentMusic!).FilePath);

        _viewModel.RefreshLibrary();

        Assert.Null(_viewModel.CurrentMusic);
        Assert.False(_player.IsPlaying);
        Assert.All(_viewModel.Musics, row => Assert.False(row.IsCurrent));
        Assert.Equal("\uE768", _viewModel.PlayPauseGlyph);
    }

    [Fact]
    public void Refresh_SansLecture_RienNeChange()
    {
        _viewModel.RefreshLibrary();

        // Sans musique en cours, chaque rafraîchissement appelle Stop par
        // précaution (initial du constructeur + celui-ci) ; aucune lecture.
        Assert.Equal(2, _player.StopCalls);
        Assert.Empty(_player.PlayedPaths);
        Assert.Equal(3, _viewModel.Musics.Count);
        Assert.False(_player.IsPlaying);
    }

    public void Dispose() => _store.Dispose();
}
