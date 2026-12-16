# Tests manuels — Issue #2 « Affichage des musiques »

Checklist des 7 scénarios de l'issue, avec le mode de vérification utilisé
(lancement manuel de l'application et/ou tests unitaires automatisés qui
couvrent le scénario).

| # | Scénario | Vérification | Résultat |
|---|----------|--------------|----------|
| 1 | Aucun dossier configuré : l'accès à la page d'accueil reste possible | La page d'accueil est l'écran unique de l'app, toujours accessible ; `MainViewModelTests.Demarrage_SansDossier_EtatVide_MaisAccueilAccessible` (état vide affiché, pas d'erreur) + lancement manuel de l'app sans dossier | ✔ |
| 2 | Aucun dossier ajouté, ou dossier vide : aucune ligne + message d'aide via le menu Fichier | `MainViewModelTests.Refresh_AvecDossierVide_EtatVideConserv` ; `MusicLibraryScanTests.Scan_DossierVide_RenvoieListeVide_EtatVide` ; visuellement : machine de test avec un dossier configuré sans musique, message « Aucune musique pour le moment… » centré, aucune ligne | ✔ |
| 3 | Dossier contenant une musique : une seule ligne affichée | `MusicLibraryScanTests.Scan_UneMusique_RenvoieUneSeuleLigne`, `MainViewModelTests.Refresh_ApresAjoutDossier_AfficheLaMusique` (l'ajout via le pop-up du menu Fichier déclenche le rafraîchissement à sa fermeture) | ✔ |
| 4 | Dossier contenant 5 musiques : 5 lignes triées alphabétiquement (insensible à la casse, tri stable) | `MusicLibraryScanTests.Scan_CinqMusiques_RenvoieCinqLignesTrieesParTitre`, `MusicSortingTests.Tri_InsensibleALaCasse_EtAlphabetique`, `MusicSortingTests.Tri_Stable_QuandLesTitresSontIdentiques` | ✔ |
| 5 | Dossier contenant 100 musiques : 13 premières lignes visibles, le reste accessible au scroll, aucune perte | `MusicLibraryScanTests.Scan_CentMusiques_ToutesPresentes_TrieesParTitre` (100 éléments présents, les 13 premiers correspondent au tri) ; la zone de liste fait 312 px = 13 lignes de 24 px, hauteur fixe, `ScrollViewer` sans pagination | ✔ |
| 6 | Métadonnées : artiste et année extraits des tags (ID3/Vorbis), absence de tag = valeur vide, sans crash | `TagLibMetadataReaderTests.Read_Mp3AvecTags_…`, `Read_FlacAvecCommentaireVorbis_…`, `Read_Mp3SansTags_ChampsVides_SansCrash`, `Read_FichierCorrompu_EntreeDegradee_SansCrash` | ✔ |
| 7 | Colonnes Durée et Taille en unités lisibles (ex. 3:45, 4.2 Mo) | `MusicFormattingTests.Duration_FormateEnMinutesSecondes`, `Duration_Inconnue_RenvoieVide`, `Size_FormateEnUnitesLisibles` ; les colonnes affichent `DurationText` / `SizeText` | ✔ |

## Reproduire les scénarios manuellement

1. Lancer l'application (`dotnet run --project BitRuisseau`).
2. Menu **Fichier → Dossiers de musique → Ajouter un dossier** : choisir un
   dossier de test (vide, 1, 5 ou 100 fichiers MP3/FLAC).
3. Fermer le pop-up : la liste de l'accueil est reconstruite, triée par titre.
4. Faire défiler la liste pour vérifier le scénario 5.
5. Réessayer avec des fichiers sans tag et un fichier corrompu pour le
   scénario 6.
