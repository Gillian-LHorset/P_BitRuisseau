using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

/// <summary>Formats lisibles affichés dans les colonnes Durée et Taille.</summary>
public class MusicFormattingTests
{
    [Theory]
    [InlineData(225, "3:45")]
    [InlineData(62, "1:02")]
    [InlineData(3723, "1:02:03")]
    public void Duration_FormateEnMinutesSecondes(int seconds, string expected)
    {
        Assert.Equal(expected, MusicFormatting.Duration(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void Duration_Inconnue_RenvoieVide()
    {
        Assert.Equal(string.Empty, MusicFormatting.Duration(TimeSpan.Zero));
    }

    [Theory]
    [InlineData(980, "980 o")]
    [InlineData(51_200, "50 Ko")]
    [InlineData(4_404_019, "4.2 Mo")]
    [InlineData(2_147_483_648, "2.00 Go")]
    public void Size_FormateEnUnitesLisibles(long bytes, string expected)
    {
        Assert.Equal(expected, MusicFormatting.Size(bytes));
    }
}
