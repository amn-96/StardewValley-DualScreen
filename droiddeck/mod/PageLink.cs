using System;
using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace DualScreen;

/// <summary>Droid Deck's "listen" link: connect, send the token line, then one message per line both ways.
/// Frames go out on their own thread; when the page falls behind, only the newest one is sent.</summary>
public sealed class PageLink : IDisposable
{
    public const int MaxLine = 1 << 20; // Droid Deck silently drops longer lines
    const int MaxUnacked = 2, RetryMs = 1000;

    public readonly ConcurrentQueue<string> Inbox = new();
    readonly int port;
    readonly string token;
    readonly object gate = new(), writeLock = new();
    readonly Queue<long> unacked = new();
    TcpClient client;
    volatile NetworkStream stream;
    byte[] pending = Array.Empty<byte>(), sending = Array.Empty<byte>();
    (int W, int H) pendingSize;
    bool hasFrame;
    volatile bool disposed;
    int frames, oversize, acks;
    long lineBytes, maxLineBytes, packTicks, ackTicks, maxAckTicks;

    public bool Connected => stream != null;

    public PageLink(int port, string token)
    {
        this.port = port;
        this.token = token;
        new Thread(Receive) { IsBackground = true }.Start();
        new Thread(SendFrames) { IsBackground = true }.Start();
    }

    public void Send(string message)
    {
        var line = Encoding.ASCII.GetBytes(message + "\n");
        Write(line, line.Length);
    }

    /// <summary>Queues a copy of the RGBA pixels, replacing any frame still waiting.</summary>
    public void SendFrame(byte[] rgba, int w, int h)
    {
        lock (gate)
        {
            if (pending.Length != rgba.Length) pending = new byte[rgba.Length];
            rgba.CopyTo(pending, 0);
            pendingSize = (w, h);
            hasFrame = true;
            Monitor.PulseAll(gate);
        }
    }

    /// <summary>What went over the link since the last call, or null if no frames did.</summary>
    public string TakeStats()
    {
        static double Ms(long ticks, int count) => ticks * 1000.0 / Stopwatch.Frequency / Math.Max(count, 1);
        lock (gate)
        {
            if (frames == 0) return null;
            var stats = $"{frames} frames: {lineBytes / frames / 1024} KB avg, {maxLineBytes / 1024} KB max, pack {Ms(packTicks, frames):0.0} ms, " +
                $"page round trip {Ms(ackTicks, acks):0} ms avg {Ms(maxAckTicks, 1):0} ms max, {oversize} too big to send";
            frames = oversize = acks = 0;
            lineBytes = maxLineBytes = packTicks = ackTicks = maxAckTicks = 0;
            return stats;
        }
    }

    public void Dispose()
    {
        disposed = true;
        client?.Close();
        lock (gate) Monitor.PulseAll(gate);
    }

    void Write(byte[] line, int count)
    {
        lock (writeLock)
        {
            try { stream?.Write(line, 0, count); }
            // Closing makes Receive reconnect.
            catch (Exception ex) when (ex is IOException or ObjectDisposedException) { client.Close(); }
        }
    }

    void Receive()
    {
        while (!disposed)
        {
            try
            {
                client = new TcpClient { NoDelay = true };
                client.Connect(IPAddress.Loopback, port);
                var connection = client.GetStream();
                connection.Write(Encoding.ASCII.GetBytes(token + "\n"));
                lock (gate)
                {
                    unacked.Clear();
                    hasFrame = false;
                    stream = connection;
                }
                using var reader = new StreamReader(connection);
                while (reader.ReadLine() is { } line)
                    if (line == "ack") Acked();
                    else Inbox.Enqueue(line);
            }
            // Droid Deck only listens while the page is showing, so refused and dropped connections are routine.
            catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException) { }
            stream = null;
            client.Close();
            Thread.Sleep(RetryMs);
        }
    }

    void Acked()
    {
        lock (gate)
        {
            if (!unacked.TryDequeue(out long sentAt)) return;
            long took = Stopwatch.GetTimestamp() - sentAt;
            ackTicks += took;
            maxAckTicks = Math.Max(maxAckTicks, took);
            acks++;
            Monitor.PulseAll(gate);
        }
    }

    /// <summary>Writes "f width height base64(zlib(rgba))" lines.</summary>
    void SendFrames()
    {
        var packed = new MemoryStream();
        var line = Array.Empty<byte>();
        while (true)
        {
            (int W, int H) size;
            lock (gate)
            {
                while (!disposed && (!hasFrame || !Connected || unacked.Count >= MaxUnacked)) Monitor.Wait(gate);
                if (disposed) return;
                (pending, sending) = (sending, pending);
                size = pendingSize;
                hasFrame = false;
            }

            long start = Stopwatch.GetTimestamp();
            packed.SetLength(0);
            using (var zlib = new ZLibStream(packed, CompressionLevel.Fastest, leaveOpen: true)) zlib.Write(sending);
            var header = $"f {size.W} {size.H} ";
            int room = header.Length + Base64.GetMaxEncodedToUtf8Length((int)packed.Length) + 1;
            if (line.Length < room) line = new byte[room];
            int n = Encoding.ASCII.GetBytes(header, 0, header.Length, line, 0);
            Base64.EncodeToUtf8(packed.GetBuffer().AsSpan(0, (int)packed.Length), line.AsSpan(n), out _, out int encoded);
            n += encoded;
            bool fits = n <= MaxLine;
            line[n++] = (byte)'\n';

            lock (gate)
            {
                frames++;
                packTicks += Stopwatch.GetTimestamp() - start;
                lineBytes += n;
                maxLineBytes = Math.Max(maxLineBytes, n);
                // A dropped line would never be acked and would stall the sender.
                if (fits) unacked.Enqueue(Stopwatch.GetTimestamp());
                else oversize++;
            }
            if (fits) Write(line, n);
        }
    }
}
