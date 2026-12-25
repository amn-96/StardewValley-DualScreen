using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using DualScreen;
using Xunit;

namespace DualScreen.Tests;

/// <summary>PageLink against a stand-in for Droid Deck's listening side.</summary>
public sealed class PageLinkTests : IDisposable
{
    readonly TcpListener droidDeck = new(IPAddress.Loopback, 0);
    readonly PageLink link;

    public PageLinkTests()
    {
        droidDeck.Start();
        link = new PageLink(((IPEndPoint)droidDeck.LocalEndpoint).Port, "secret");
    }

    public void Dispose()
    {
        link.Dispose();
        droidDeck.Stop();
    }

    (TcpClient Client, StreamReader Lines, StreamWriter Page) Accept()
    {
        var client = droidDeck.AcceptTcpClient();
        client.ReceiveTimeout = 5000;
        var lines = new StreamReader(client.GetStream());
        Assert.Equal("secret", lines.ReadLine());
        Assert.True(SpinWait.SpinUntil(() => link.Connected, 5000));
        return (client, lines, new StreamWriter(client.GetStream()) { AutoFlush = true, NewLine = "\n" });
    }

    static byte[] Frame(byte fill) => Enumerable.Repeat(fill, 4 * 4 * 4).ToArray();

    static byte[] Pixels(string line)
    {
        var part = line.Split(' ');
        Assert.Equal(new[] { "f", "4", "4" }, part[..3]);
        using var unpacked = new MemoryStream();
        new ZLibStream(new MemoryStream(Convert.FromBase64String(part[3])), CompressionMode.Decompress).CopyTo(unpacked);
        return unpacked.ToArray();
    }

    [Fact]
    public async Task HoldsBackUntilThePageAcks_ThenSendsOnlyTheNewestFrame()
    {
        var (_, lines, page) = Accept();
        link.SendFrame(Frame(1), 4, 4);
        Assert.Equal(Frame(1), Pixels(lines.ReadLine()));
        link.SendFrame(Frame(2), 4, 4);
        Assert.Equal(Frame(2), Pixels(lines.ReadLine()));

        link.SendFrame(Frame(3), 4, 4);
        link.SendFrame(Frame(4), 4, 4);
        var next = Task.Run(lines.ReadLine);
        Assert.NotSame(next, await Task.WhenAny(next, Task.Delay(200)));

        page.WriteLine("ack");
        Assert.Equal(Frame(4), Pixels(await next));
    }

    [Fact]
    public void PassesPageMessagesOn_AndReconnectsWithTheToken()
    {
        var (client, _, page) = Accept();
        page.WriteLine("t 0 10 20");
        string message = null;
        Assert.True(SpinWait.SpinUntil(() => link.Inbox.TryDequeue(out message), 5000));
        Assert.Equal("t 0 10 20", message);

        client.Close();
        var (_, lines, _) = Accept();
        link.Send("care 1 0 0");
        Assert.Equal("care 1 0 0", lines.ReadLine());
    }
}
