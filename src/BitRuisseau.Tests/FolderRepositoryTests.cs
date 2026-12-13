using BitRuisseau.Core;
using Xunit;

namespace BitRuisseau.Tests;

/// <summary>
/// Tests du dépôt des dossiers de musique : ajout, suppression,
/// persistance JSON aller-retour et purge des chemins inexistants.
/// </summary>
public class FolderRepositoryTests : IDisposable
{
    private readonly string _storeDirectory;

    public FolderRepositoryTests()
    {
        _storeDirectory = Path.Combine(Path.GetTempPath(), "bitruisseau-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_storeDirectory);
    }

    public void Dispose()
    {
        Directory.Delete(_storeDirectory, recursive: true);
    }

    private string NouveauDossierSurDisque(string nom)
    {
        string chemin = Path.Combine(_storeDirectory, nom);
        Directory.CreateDirectory(chemin);
        return chemin;
    }

    [Fact]
    public void Add_AjouteLeDossierALaListe()
    {
        var repository = new FolderRepository(_storeDirectory);
        string dossier = NouveauDossierSurDisque("Musique");

        bool ajouté = repository.Add(dossier);

        Assert.True(ajouté);
        Assert.Single(repository.Folders);
        Assert.Equal(dossier, repository.Folders[0].FullPath);
    }

    [Fact]
    public void Add_IgnoreUnDossierDejaRepertorie()
    {
        var repository = new FolderRepository(_storeDirectory);
        string dossier = NouveauDossierSurDisque("Musique");
        repository.Add(dossier);

        repository.Add(dossier.ToUpperInvariant());

        Assert.Single(repository.Folders);
    }

    [Fact]
    public void Remove_RetireLeDossierDeLaListe()
    {
        var repository = new FolderRepository(_storeDirectory);
        string musique = NouveauDossierSurDisque("Musique");
        string rock = NouveauDossierSurDisque("Rock");
        repository.Add(musique);
        repository.Add(rock);

        bool supprimé = repository.Remove(repository.Folders[0]);

        Assert.True(supprimé);
        Assert.Single(repository.Folders);
        Assert.Equal(rock, repository.Folders[0].FullPath);
    }

    [Fact]
    public void Remove_LeDernierDossierVideLaListe()
    {
        var repository = new FolderRepository(_storeDirectory);
        string dossier = NouveauDossierSurDisque("Musique");
        repository.Add(dossier);

        repository.Remove(repository.Folders[0]);

        Assert.Empty(repository.Folders);

        // La suppression est persistée : un nouveau chargement reste vide.
        var rechargé = new FolderRepository(_storeDirectory);
        rechargé.Load();
        Assert.Empty(rechargé.Folders);
    }

    [Fact]
    public void LesDossiersAjoutes_SontPersistesEnJson()
    {
        string musique = NouveauDossierSurDisque("Musique");
        string jazz = NouveauDossierSurDisque("Jazz");
        var premier = new FolderRepository(_storeDirectory);
        premier.Add(musique);
        premier.Add(jazz);

        // Un nouveau dépôt relit la même persistance (survit au redémarrage).
        var redémarré = new FolderRepository(_storeDirectory);
        redémarré.Load();

        Assert.Equal(2, redémarré.Folders.Count);
        Assert.Equal(musique, redémarré.Folders[0].FullPath);
        Assert.Equal(jazz, redémarré.Folders[1].FullPath);
    }

    [Fact]
    public void Load_NeGardeQueLesDossiersExistantsSurLeDisque()
    {
        var premier = new FolderRepository(_storeDirectory);
        string existant = NouveauDossierSurDisque("Existant");
        string disparu = NouveauDossierSurDisque("Disparu");
        premier.Add(existant);
        premier.Add(disparu);
        Directory.Delete(disparu);

        var rechargé = new FolderRepository(_storeDirectory);
        rechargé.Load();

        // Le dossier disparu du disque n'est plus listé, ni dans la persistance.
        Assert.Single(rechargé.Folders);
        Assert.Equal(existant, rechargé.Folders[0].FullPath);

        string storePath = Path.Combine(_storeDirectory, FolderRepository.StoreFileName);
        List<string> persistés = System.Text.Json.JsonSerializer.Deserialize<List<string>>(File.ReadAllText(storePath))!;
        Assert.Equal([existant], persistés);
    }

    [Fact]
    public void Load_SansPersistance_DonneUneListeVide()
    {
        var repository = new FolderRepository(_storeDirectory);

        repository.Load();

        Assert.Empty(repository.Folders);
    }
}
