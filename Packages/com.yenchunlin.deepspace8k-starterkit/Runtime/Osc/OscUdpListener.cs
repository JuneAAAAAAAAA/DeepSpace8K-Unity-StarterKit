// Deep Space 8K Unity Starter Kit
// Background UDP listener that turns datagrams into OSC messages.
//
// Lineage: the threaded "receive on a background thread, dispatch on the main thread" pattern
// comes from Tiago Martins' template. The robustness rules below come from Yenchun Lin's Bubble Tea
// fixes in July 2026, when tracking froze once about 8 visitors were in the space:
//   1. Always parse the COMPLETE datagram returned by UdpClient.Receive (no fixed-size buffer).
//   2. A try/catch INSIDE the reader loop: one bad packet can never kill the thread.
//   3. A bounded queue: if the main thread stalls, the oldest messages are dropped, not the newest.
//   4. Diagnostic counters, so "is the tracker still sending?" can be answered on site.
// Kit addition: a larger OS socket receive buffer, so bursts are not dropped by Windows.

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace DeepSpaceKit.Osc
{
    /// <summary>
    /// Receives UDP datagrams on a background thread, parses them as OSC (OscCodec) and queues the messages
    /// for the main thread (Drain). Thread safety: the queue is only touched under queueLock; the counters are
    /// written by the reader thread only and read by the main thread (volatile ints).
    /// </summary>
    public sealed class OscUdpListener : IDisposable
    {
        /// <summary>
        /// UDP port. Pass 0 to the constructor to let the operating system pick a free port (used by the tests,
        /// so parallel test runs never collide); after Start() this is the port that was actually opened.
        /// </summary>
        public int Port { get; private set; }
        /// <summary>Queue limit in messages; when the main thread falls behind, the OLDEST messages are dropped.</summary>
        public int MaxQueuedMessages { get; set; } = 4096;
        /// <summary>Messages waiting for the main thread (diagnostics).</summary>
        public int QueuedMessages { get { lock (queueLock) return queue.Count; } }

        /// <summary>True while the reader thread is alive and listening.</summary>
        public bool IsRunning => running && thread != null && thread.IsAlive;
        public string LastError { get; private set; }
        /// <summary>True if <see cref="Start"/> failed because another program already uses the port.</summary>
        public bool PortInUse { get; private set; }

        // Diagnostics (written by the reader thread, read by the main thread).
        public int PacketsReceived => packetsReceived;
        public int MessagesReceived => messagesReceived;
        public int ParseErrors => parseErrors;
        public int DroppedMessages => droppedMessages;
        public int LargestPacketBytes => largestPacket;
        public int LastPacketBytes => lastPacket;
        /// <summary>Seconds since the last datagram, or -1 when nothing has arrived yet.</summary>
        public float SecondsSinceLastPacket => lastPacketTick == 0 ? -1f : unchecked(Environment.TickCount - lastPacketTick) / 1000f;

        volatile bool running;
        volatile int packetsReceived, messagesReceived, parseErrors, droppedMessages, largestPacket, lastPacket;
        volatile int lastPacketTick;

        UdpClient client;
        Thread thread;
        readonly object queueLock = new object();
        readonly List<OscMessage> queue = new List<OscMessage>(256);

        public OscUdpListener(int port)
        {
            Port = port;
        }

        /// <summary>Opens the port and starts the reader thread. Returns false (and sets LastError) when the port cannot be opened.</summary>
        public bool Start()
        {
            if (running) return true;
            try
            {
                client = new UdpClient(AddressFamily.InterNetwork);
                // No ReuseAddress on purpose: if another app already uses the port we want a clear error.
                client.Client.ReceiveBufferSize = 1 << 20; // 1 MB OS buffer for bursts
                client.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
                Port = ((IPEndPoint)client.Client.LocalEndPoint).Port; // the real port when 0 was requested
            }
            catch (Exception e)
            {
                LastError = $"Could not open UDP port {Port}: {e.Message}";
                PortInUse = e is SocketException socketError && socketError.SocketErrorCode == SocketError.AddressAlreadyInUse;
                client?.Close();
                client = null;
                return false;
            }

            LastError = null;
            running = true;
            thread = new Thread(ReadLoop) { IsBackground = true, Name = $"OSC UDP {Port}" };
            thread.Start();
            return true;
        }

        /// <summary>Closes the port and stops the reader thread (closing the socket unblocks Receive). Safe to call twice.</summary>
        public void Stop()
        {
            running = false;
            try { client?.Close(); } catch { /* closing an already closed socket */ }
            client = null;
            if (thread != null && thread.IsAlive) thread.Join(200);
            thread = null;
        }

        public void Dispose() => Stop();

        /// <summary>Moves all queued messages into <paramref name="target"/>. Call from the main thread.</summary>
        public int Drain(List<OscMessage> target)
        {
            lock (queueLock)
            {
                int n = queue.Count;
                if (n > 0)
                {
                    target.AddRange(queue);
                    queue.Clear();
                }
                return n;
            }
        }

        /// <summary>
        /// [Bubble Tea · Yenchun Lin · 2026-07] from Assets/Scripts/OSC Utils/OSCReceiver.cs Read() — the reader thread.
        /// The try/catch is INSIDE the loop: one bad packet, parse error or socket hiccup must never kill the
        /// reader thread (a dead reader silently freezes all tracking). The kit keeps this logic; it only moves
        /// the parsing into OscCodec and the queue into a typed List.
        /// </summary>
        void ReadLoop()
        {
            var parsed = new List<OscMessage>(64);
            var remote = new IPEndPoint(IPAddress.Any, 0);

            while (running)
            {
                byte[] datagram;
                try
                {
                    UdpClient c = client;
                    if (c == null) break;
                    // [Bubble Tea · Yenchun Lin · 2026-07] Blocks until a datagram arrives and returns the COMPLETE datagram,
                    // whatever its size. No fixed-size staging buffer: before, packets larger than maxUdpPacketSize
                    // (512 bytes in the Bubble Tea scene) were dropped entirely, which froze all tracking once the
                    // per-frame TUIO bundle grew past that size (the bundle contains one "set" per tracked person).
                    datagram = c.Receive(ref remote);
                }
                catch (SocketException)
                {
                    if (!running) break;
                    Thread.Sleep(5);
                    continue;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception e)
                {
                    LastError = e.Message;
                    Thread.Sleep(5);
                    continue;
                }

                if (datagram == null || datagram.Length == 0) continue;

                lastPacketTick = Environment.TickCount == 0 ? 1 : Environment.TickCount;
                packetsReceived++;
                lastPacket = datagram.Length;
                if (datagram.Length > largestPacket) largestPacket = datagram.Length;

                try
                {
                    parsed.Clear();
                    if (!OscCodec.TryParsePacket(datagram, parsed)) parseErrors++;
                    if (parsed.Count == 0) continue;

                    // [Bubble Tea · Yenchun Lin · 2026-07] bounded queue: when full (main thread stalled), drop the OLDEST
                    // messages so fresh tracking data still gets through. Default limit 4096 as in Bubble Tea.
                    lock (queueLock)
                    {
                        int overflow = queue.Count + parsed.Count - MaxQueuedMessages;
                        if (overflow > 0)
                        {
                            int remove = Math.Min(overflow, queue.Count);
                            queue.RemoveRange(0, remove);
                            droppedMessages += overflow;
                        }
                        queue.AddRange(parsed);
                    }
                    messagesReceived += parsed.Count;
                }
                catch (Exception e)
                {
                    parseErrors++;
                    LastError = e.Message;
                }
            }
        }
    }
}
