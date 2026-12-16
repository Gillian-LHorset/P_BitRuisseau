using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

/// <summary>
/// Navigation dans la playlist : piste suivante et précédente, rebouclage
/// en début et fin de liste, listes vides et à piste unique.
/// </summary>
public class PlaylistNavigatorTests
{
    [Theory]
    [InlineData(-1, 5, 0)]  // sans piste en cours : on démarre au début
    [InlineData(0, 5, 1)]
    [InlineData(3, 5, 4)]
    [InlineData(4, 5, 0)]   // fin de liste : rebouclage
    [InlineData(0, 1, 0)]   // piste unique : on reste dessus
    public void Next_CalculeLIndiceSuivant(int currentIndex, int count, int expected)
    {
        Assert.Equal(expected, PlaylistNavigator.Next(currentIndex, count));
    }

    [Theory]
    [InlineData(-1, 5, 4)]  // sans piste en cours : on part de la fin
    [InlineData(4, 5, 3)]
    [InlineData(1, 5, 0)]
    [InlineData(0, 5, 4)]   // début de liste : rebouclage
    [InlineData(0, 1, 0)]   // piste unique : on reste dessus
    public void Previous_CalculeLIndicePrecedent(int currentIndex, int count, int expected)
    {
        Assert.Equal(expected, PlaylistNavigator.Previous(currentIndex, count));
    }

    [Fact]
    public void Liste_Vide_RenvoieIndiceSentinelle()
    {
        Assert.Equal(-1, PlaylistNavigator.Next(0, 0));
        Assert.Equal(-1, PlaylistNavigator.Previous(0, 0));
    }
}
