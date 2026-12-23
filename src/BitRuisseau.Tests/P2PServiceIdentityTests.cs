using BitRuisseau.Core.Network;
using BitRuisseau.Core.Services;
using Xunit;

namespace BitRuisseau.Tests;

public class P2PServiceIdentityTests
{
    [Fact]
    public async Task IdentityFile_ReutiliseLeMemePeerIdAuxRedemarrements()
    {
        if (!System.Net.Quic.QuicListener.IsSupported)
        {
            return; // Test d'intégration réservé aux plateformes avec support QUIC.
        }

        using var files = new TempDirectory();
        string identityPath = Path.Combine(files.FullPath, "identity.bin");

        string firstPeerId = await StartAndGetPeerIdAsync(identityPath);
        string secondPeerId = await StartAndGetPeerIdAsync(identityPath);

        Assert.Equal(firstPeerId, secondPeerId);
        Assert.True(File.Exists(identityPath));
    }

    private static async Task<string> StartAndGetPeerIdAsync(string identityPath)
    {
        var catalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        await using var service = new P2PService(catalog, identityPath);
        await service.StartAsync(enableMdns: false);
        string address = service.ListenAddresses.First(
            item => item.Contains("/p2p/", StringComparison.Ordinal));
        return address.Split('/').Last();
    }
}
