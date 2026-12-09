using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace RumbleReShaded
{
    // The socket half of the live link (LiveLink.cs is the half that touches the game). One client
    // at a time, on this PC only, sending one JSON message per line. A thread waits on the socket;
    // nothing here runs game code, so messages queue up for the main thread to take in TryRead.
    //
    // WHY A HANDSHAKE ON A LOCALHOST PORT: any web page can make a browser send bytes to 127.0.0.1.
    // Its first line is "POST / HTTP/1.1", though, not the hello below, so it is dropped before
    // anything it sends is looked at.
    internal sealed class LiveLinkServer : IDisposable
    {
        public const int DefaultPort = 47810;
        public const string Hello = "rrs-live-link";
        public const int ProtocolVersion = 1;

        private const int LongestLineBytes = 1 << 20;
        private const int HandshakeMilliseconds = 2000;

        // A write that cannot finish must not hold the Unity main thread, which is where Send is
        // called from: this turns a client that has stopped reading into an IOException rather than
        // a hang. Generous, because a healthy client on loopback answers in microseconds.
        private const int SendMilliseconds = 1000;

        // The reader takes lines faster than a frame can apply them, so the queue needs a ceiling or
        // a flooding client grows it without limit. Oldest goes first: a look or a global replaces
        // the last for its pack, so the newest state is the state worth keeping.
        private const int MaxQueuedMessages = 256;

        // Replies waiting for the writer thread. Small: only a hello is ever answered, and a client
        // that has not read the last one will not read a hundred more.
        private const int MaxQueuedReplies = 64;

        // How long the writer waits when it has nothing to send. Short enough that a reply is not
        // visibly late, long enough that an idle link costs nothing.
        private const int WriterIdleMilliseconds = 5;

        private readonly TcpListener listener;
        private readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<string> outgoing = new ConcurrentQueue<string>();
        private volatile TcpClient client;
        private volatile bool stopped;

        /// <summary>The port really listened on: asking for 0 picks a free one.</summary>
        public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

        /// <summary>Starts listening. Throws if the port is taken.</summary>
        public LiveLinkServer(int port = DefaultPort)
        {
            listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            new Thread(Listen) { IsBackground = true, Name = "RRS live link" }.Start();
        }

        /// <summary>The next message for the main thread. A null line means the client left.</summary>
        public bool TryRead(out string line) => incoming.TryDequeue(out line);

        /// <summary>Queues one line for the client, if there is one. A client that has gone is dropped by the reader.</summary>
        public void Send(string line)
        {
            // Deliberately does NOT touch the socket. This is called from the Unity main thread, and
            // a client that has stopped reading would hold it for as long as the write took: with a
            // 1 s SendTimeout the self-test still measured a 1.00 s stall, which in VR is a freeze.
            // The writer thread owns the socket; the worst this can now cost is a dropped reply.
            if (client == null) return;

            while (outgoing.Count >= MaxQueuedReplies) outgoing.TryDequeue(out _);
            outgoing.Enqueue(line);
        }

        // One per accepted client, so nothing on the main thread ever waits on the network. Ends when
        // the client is replaced or the server stops; a write that fails closes the socket, which
        // makes the reader's own Read throw and hands this client's packs back.
        private void Write(TcpClient target)
        {
            try
            {
                var stream = target.GetStream();
                while (!stopped && client == target)
                {
                    if (!outgoing.TryDequeue(out var line))
                    {
                        Thread.Sleep(WriterIdleMilliseconds);
                        continue;
                    }

                    var bytes = Encoding.UTF8.GetBytes(line + "\n");
                    stream.Write(bytes, 0, bytes.Length);
                }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException or SocketException)
            {
                try { target.Close(); } catch { }
            }
        }

        private void Listen()
        {
            while (!stopped)
            {
                try
                {
                    using var accepted = listener.AcceptTcpClient();
                    Serve(accepted);
                }
                catch (Exception e) when (e is SocketException or IOException or ObjectDisposedException or InvalidOperationException) { }
                finally
                {
                    if (client != null) incoming.Enqueue(null);
                    client = null;
                }
            }
        }

        private void Serve(TcpClient accepted)
        {
            accepted.NoDelay = true;
            accepted.ReceiveTimeout = HandshakeMilliseconds;
            accepted.SendTimeout = SendMilliseconds;
            var stream = accepted.GetStream();
            var line = new MemoryStream();
            var buffer = new byte[8192];
            var greeted = false;

            while (true)
            {
                var read = stream.Read(buffer, 0, buffer.Length);
                if (read == 0) return;
                for (var i = 0; i < read; i++)
                {
                    if (buffer[i] != (byte)'\n') { line.WriteByte(buffer[i]); continue; }

                    var text = Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length);
                    line.SetLength(0);
                    if (!greeted)
                    {
                        if (!IsHello(text)) return;
                        greeted = true;
                        accepted.ReceiveTimeout = 0;
                        // Anything queued for a client that has gone is not this one's business.
                        while (outgoing.TryDequeue(out _)) { }
                        client = accepted;
                        new Thread(() => Write(accepted)) { IsBackground = true, Name = "RRS live link writer" }.Start();
                    }
                    while (incoming.Count >= MaxQueuedMessages) incoming.TryDequeue(out _);
                    incoming.Enqueue(text);
                }
                if (line.Length > LongestLineBytes) return;
            }
        }

        private static bool IsHello(string text)
        {
            try
            {
                using var message = JsonDocument.Parse(text);
                return message.RootElement.ValueKind == JsonValueKind.Object
                    && message.RootElement.TryGetProperty("hello", out var hello)
                    && hello.ValueKind == JsonValueKind.String && hello.GetString() == Hello;
            }
            catch (JsonException) { return false; }
        }

        public void Dispose()
        {
            stopped = true;
            listener.Stop();
            client?.Close();
        }
    }
}
