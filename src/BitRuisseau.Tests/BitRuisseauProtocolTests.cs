using System.Runtime.CompilerServices;
using BitRuisseau.Core.Network;
using BitRuisseau.Core.Network.Proto;
using BitRuisseau.Core.Services;
using Google.Protobuf;
using Nethermind.Libp2p.Core;
using Nethermind.Libp2p.Core.Exceptions;
using Xunit;

namespace BitRuisseau.Tests;

public class BitRuisseauProtocolTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    [Fact]
    public async Task DialAsync_EcritProtobufBrutSansPrefixe()
    {
        var request = new Request
        {
            SearchRequest = new SearchRequest { Query = "daft" }
        };
        var expectedResponse = new Response
        {
            SearchResponse = new SearchResponse { Name = "Alice" }
        };
        expectedResponse.SearchResponse.Songs.Add(new Song
        {
            Hash = new string('a', 64),
            Title = "Da Funk"
        });
        byte[] responseBytes = expectedResponse.ToByteArray();
        var channel = new FakeChannel(ReadResult.Ok(responseBytes), ReadResult.Ended);
        BitRuisseauProtocol protocol = CreateProtocol();

        Response response = await protocol.DialAsync(channel, null!, request);

        Assert.Equal(request.ToByteArray(), channel.Written.ToArray());
        Assert.True(channel.EofWritten);
        Assert.Equal("Alice", response.SearchResponse.Name);
        Assert.Equal("Da Funk", Assert.Single(response.SearchResponse.Songs).Title);
    }

    [Fact]
    public async Task ListenAsync_EcritReponseBruteSansPrefixe()
    {
        TestAudioFactory.CreateMp3(
            _temp.FullPath, "da-funk.mp3", title: "Da Funk", artist: "Daft Punk");
        var catalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
        await catalog.RefreshAsync(new[] { _temp.FullPath });
        var handler = new MusicProtocolHandler(catalog);
        var protocol = new BitRuisseauProtocol(handler);
        var request = new Request
        {
            SearchRequest = new SearchRequest { Query = "daft" }
        };
        Response expected = await handler.HandleAsync(request);
        var channel = new FakeChannel(ReadResult.Ok(request.ToByteArray()), ReadResult.Ended);

        await protocol.ListenAsync(channel, null!);

        Assert.Equal(expected.ToByteArray(), channel.Written.ToArray());
        Assert.True(channel.EofWritten);
        Assert.True(channel.Closed);
    }

    [Fact]
    public async Task ListenAsync_CanalAborte_EstIgnore()
    {
        BitRuisseauProtocol protocol = CreateProtocol();
        var channel = new FakeChannel(ReadResult.Aborted);

        await protocol.ListenAsync(channel, null!);

        Assert.False(channel.Closed);
    }

    [Fact]
    public async Task ListenAsync_CanalFermePendantLecture_EstIgnore()
    {
        var channel = new FakeChannel { ReadException = new ChannelClosedException() };

        await CreateProtocol().ListenAsync(channel, null!);

        Assert.False(channel.Closed);
    }

    [Fact]
    public async Task ListenAsync_CanalFermePendantEcriture_EstIgnore()
    {
        byte[] requestBytes = new Request
        {
            SearchRequest = new SearchRequest { Query = "daft" }
        }.ToByteArray();
        var channel = new FakeChannel(ReadResult.Ok(requestBytes), ReadResult.Ended)
        {
            WriteException = new ChannelClosedException()
        };

        await CreateProtocol().ListenAsync(channel, null!);

        Assert.False(channel.Closed);
    }

    [Fact]
    public async Task ListenAsync_AnnulationPendantTraitement_EstIgnoree()
    {
        using var cancellation = new CancellationTokenSource();
        byte[] requestBytes = new Request
        {
            SearchRequest = new SearchRequest { Query = "daft" }
        }.ToByteArray();
        var channel = new FakeChannel(ReadResult.Ok(requestBytes), ReadResult.Ended)
        {
            Cancellation = cancellation,
            AfterEnd = () => cancellation.Cancel()
        };

        await CreateProtocol().ListenAsync(channel, null!);

        Assert.False(channel.Closed);
    }

    [Fact]
    public async Task ListenAsync_RequeteTroncee_EstIgnoree()
    {
        BitRuisseauProtocol protocol = CreateProtocol();
        byte[] requestBytes = new Request
        {
            SearchRequest = new SearchRequest { Query = "daft" }
        }.ToByteArray();
        var channel = new FakeChannel(
            ReadResult.Ok(requestBytes.Take(requestBytes.Length - 1).ToArray()),
            ReadResult.Ended);

        await protocol.ListenAsync(channel, null!);

        Assert.False(channel.Closed);
    }

    [Fact]
    public async Task DialAsync_CanalFerme_LeveIOException()
    {
        var channel = new FakeChannel { WriteException = new ChannelClosedException() };

        await Assert.ThrowsAsync<IOException>(() =>
            CreateProtocol().DialAsync(channel, null!, new Request()));
    }

    [Fact]
    public async Task DialAsync_Annulation_PropageOperationCanceledException()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var channel = new FakeChannel { Cancellation = cancellation };

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            CreateProtocol().DialAsync(channel, null!, new Request()));
    }

    [Fact]
    public async Task DialAsync_RequeteSuperieureA1Mio_EstRefusee()
    {
        var request = new Request
        {
            SearchRequest = new SearchRequest { Query = new string('x', BitRuisseauProtocol.MaxRequestBytes) }
        };
        var channel = new FakeChannel();

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            CreateProtocol().DialAsync(channel, null!, request));

        Assert.Empty(channel.Written);
    }

    [Fact]
    public async Task DialAsync_ReponseSuperieureA10Mio_EstRefusee()
    {
        var channel = new FakeChannel(
            ReadResult.Ok(new byte[BitRuisseauProtocol.MaxResponseBytes + 1]));

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            CreateProtocol().DialAsync(channel, null!, new Request()));
    }

    [Fact]
    public void Mapper_NormaliseHashEnHexMinusculesDe64Caracteres()
    {
        string uppercaseHash = new('A', 64);
        var music = new SharedMusic(uppercaseHash, "Titre", "Artiste", "Album",
            1, "musique.mp3", 1);

        Song proto = MusicProtoMapper.ToProto(music);
        SharedMusic copy = MusicProtoMapper.ToSharedMusic(new Song { Hash = uppercaseHash });

        Assert.Equal(uppercaseHash.ToLowerInvariant(), proto.Hash);
        Assert.Equal(64, proto.Hash.Length);
        Assert.Equal(proto.Hash, copy.Hash);
    }

    [Fact]
    public void Constantes_RespectentLesDecisionsDuProtocole()
    {
        Assert.Equal("/bitruisseau/1.0.0", BitRuisseauProtocol.ProtocolId);
        Assert.Equal(256 * 1024, MusicProtocolHandler.ChunkSize);
        Assert.Equal(1024 * 1024, BitRuisseauProtocol.MaxRequestBytes);
        Assert.Equal(10 * 1024 * 1024, BitRuisseauProtocol.MaxResponseBytes);
    }

    public void Dispose() => _temp.Dispose();

    private static BitRuisseauProtocol CreateProtocol() => new(
        new MusicProtocolHandler(new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()))));

    private sealed class FakeChannel : IChannel
    {
        private readonly Queue<ReadResult> _reads;

        public FakeChannel(params ReadResult[] reads) => _reads = new Queue<ReadResult>(reads);

        public List<byte> Written { get; } = new();
        public bool EofWritten { get; private set; }
        public bool Closed { get; private set; }
        public Exception? ReadException { get; init; }
        public Exception? WriteException { get; init; }
        public CancellationTokenSource? Cancellation { get; init; }
        public Action? AfterEnd { get; init; }
        public CancellationToken CancellationToken => Cancellation?.Token ?? CancellationToken.None;

        public ValueTask<ReadResult> ReadAsync(
            int length, ReadBlockingMode blockingMode = ReadBlockingMode.WaitAll,
            CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            if (ReadException is not null)
            {
                throw ReadException;
            }
            if (_reads.Count == 0)
            {
                throw new InvalidOperationException("Aucun résultat de lecture configuré.");
            }
            ReadResult result = _reads.Dequeue();
            if (result.Result == IOResult.Ended)
            {
                AfterEnd?.Invoke();
            }
            return ValueTask.FromResult(result);
        }

        public ValueTask<IOResult> WriteAsync(
            ReadOnlyMemory<byte> bytes, CancellationToken token = default)
        {
            if (WriteException is not null)
            {
                throw WriteException;
            }
            Written.AddRange(bytes.ToArray());
            return ValueTask.FromResult(IOResult.Ok);
        }

        public ValueTask<IOResult> WriteEofAsync(CancellationToken token = default)
        {
            EofWritten = true;
            return ValueTask.FromResult(IOResult.Ok);
        }

        public ValueTask CloseAsync()
        {
            Closed = true;
            return ValueTask.CompletedTask;
        }

        public ValueTask AbortAsync() => ValueTask.CompletedTask;
        public ValueTask CloseReadAsync() => ValueTask.CompletedTask;
        public TaskAwaiter GetAwaiter() => Task.CompletedTask.GetAwaiter();
    }
}
