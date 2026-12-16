namespace BitRuisseau.Core.Services;

/// <summary>
/// Navigation dans la playlist de la page d'accueil : piste suivante et
/// précédente, avec rebouclage en fin (et début) de liste.
/// Logique pure, testée sans lecteur audio ni fichiers réels.
/// </summary>
public static class PlaylistNavigator
{
    /// <summary>
    /// Indice de la piste suivante. Sans piste courante, on part de la
    /// première ; en fin de liste, on reboucle sur la première. -1 si vide.
    /// </summary>
    public static int Next(int currentIndex, int count)
    {
        return count == 0 ? -1 : (currentIndex + 1) % count;
    }

    /// <summary>
    /// Indice de la piste précédente. Sans piste courante, on part de la
    /// dernière ; en début de liste, on reboucle sur la dernière. -1 si vide.
    /// </summary>
    public static int Previous(int currentIndex, int count)
    {
        if (count == 0)
        {
            return -1;
        }

        return currentIndex < 0 ? count - 1 : (currentIndex - 1 + count) % count;
    }
}
