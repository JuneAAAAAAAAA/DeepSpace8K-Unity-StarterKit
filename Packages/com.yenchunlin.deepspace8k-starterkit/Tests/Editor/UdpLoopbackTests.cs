// Deep Space 8K Unity Starter Kit — real network test: TUIO packets over UDP on this computer.
// Sends real-tracker-style bundles (one "set" per person) to the kit's UDP listener and checks that
// nothing is lost. This is the laptop version of the July 2026 on-site problem.
// Every test opens port 0 (= a free port chosen by the operating system), so the tests never collide with a
// running tracker, a Unity scene on 3333, or another test run on the same computer.

using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Sockets;
using System.Threading;
using DeepSpaceKit.Osc;
using DeepSpaceKit.Tuio;
using NUnit.Framework;

namespace DeepSpaceKit.Tests
{
    public class UdpLoopbackTests
    {
        static OscUdpListener StartListener(int maxQueued = 4096)
        {
            var listener = new OscUdpListener(0) { MaxQueuedMessages = maxQueued };
            Assert.IsTrue(listener.Start(), listener.LastError);
            Assert.Greater(listener.Port, 0, "the operating system picked a real port");
            return listener;
        }

        /// <summary>Drains until <paramref name="expected"/> messages arrived or 2 s passed.</summary>
        static List<OscMessage> Collect(OscUdpListener listener, int expected)
        {
            var messages = new List<OscMessage>();
            var watch = Stopwatch.StartNew();
            while (messages.Count < expected && watch.ElapsedMilliseconds < 2000)
            {
                listener.Drain(messages);
                Thread.Sleep(5);
            }
            return messages;
        }

        [TestCase(1)]
        [TestCase(8)]
        [TestCase(30)]
        public void Frames_ArriveComplete_AndTrackerSeesEveryone(int people)
        {
            using (var listener = StartListener())
            using (var sender = new TuioUdpSender("127.0.0.1", listener.Port))
            {
                var points = new List<TuioPoint>();
                for (int i = 0; i < people; i++) points.Add(new TuioPoint(1 + i, (i + 0.5f) / people, 0.3f));

                const int frames = 20;
                for (int f = 0; f < frames; f++)
                {
                    Assert.IsTrue(sender.SendFrame(points), sender.LastError);
                    Thread.Sleep(2);
                }

                int expected = frames * (people + 3);
                List<OscMessage> messages = Collect(listener, expected);

                Assert.AreEqual(frames, listener.PacketsReceived, "every UDP packet arrived");
                Assert.AreEqual(0, listener.ParseErrors);
                Assert.AreEqual(expected, messages.Count);
                if (people >= 8) Assert.Greater(listener.LargestPacketBytes, 512);

                var tracker = new TuioCursorTracker();
                foreach (OscMessage m in messages) tracker.Process(m, 0);
                Assert.AreEqual(people, tracker.ActiveCursorCount);
                Assert.AreEqual(frames, tracker.LastFrame);
                Assert.AreEqual(0, tracker.MissedFrames);
            }
        }

        [Test]
        public void PortInUse_ReportsError_InsteadOfThrowing()
        {
            using (var first = StartListener())
            using (var second = new OscUdpListener(first.Port))
            {
                Assert.IsFalse(second.Start());
                StringAssert.Contains(first.Port.ToString(), second.LastError);
                Assert.IsFalse(second.IsRunning);
            }
        }

        [Test]
        public void Stop_ReleasesThePort_SoItCanBeOpenedAgain()
        {
            int port;
            using (var first = StartListener())
            {
                port = first.Port;
                first.Stop();
                Assert.IsFalse(first.IsRunning);
            }
            using (var again = new OscUdpListener(port))
            using (var sender = new TuioUdpSender("127.0.0.1", port))
            {
                Assert.IsTrue(again.Start(), again.LastError);
                sender.SendFrame(new List<TuioPoint> { new TuioPoint(1, 0.5f, 0.5f) });
                Assert.AreEqual(4, Collect(again, 4).Count, "the reopened port receives data");
            }
        }

        [Test]
        public void QueueOverflow_DropsOldest_AndCounts()
        {
            using (var listener = StartListener(maxQueued: 50))
            using (var sender = new TuioUdpSender("127.0.0.1", listener.Port))
            {
                var points = new List<TuioPoint> { new TuioPoint(1, 0.5f, 0.5f) };
                for (int f = 0; f < 40; f++) { sender.SendFrame(points); Thread.Sleep(1); } // 40 x 4 = 160 messages, nobody drains

                var watch = Stopwatch.StartNew();
                while (listener.PacketsReceived < 40 && watch.ElapsedMilliseconds < 2000) Thread.Sleep(5);

                var messages = new List<OscMessage>();
                listener.Drain(messages);
                Assert.LessOrEqual(messages.Count, 50);
                Assert.Greater(listener.DroppedMessages, 0);
                Assert.AreEqual(160, messages.Count + listener.DroppedMessages, "every message is either queued or counted as dropped");
                Assert.AreEqual("fseq", messages[messages.Count - 1].GetString(0), "the newest data is kept");
            }
        }

        /// <summary>
        /// Thread safety: the reader thread fills the queue while the main thread drains it. Nothing may be lost,
        /// duplicated or reordered (the fseq of each sender must arrive as 1, 2, 3, ...).
        /// </summary>
        [Test]
        public void DrainWhileReceiving_FromSeveralSenders_LosesNothing()
        {
            const int senders = 3, framesEach = 300;
            using (var listener = StartListener(maxQueued: 100000))
            {
                var threads = new List<Thread>();
                for (int s = 0; s < senders; s++)
                {
                    int id = s;
                    var t = new Thread(() =>
                    {
                        using (var sender = new TuioUdpSender("127.0.0.1", listener.Port))
                        {
                            var points = new List<TuioPoint> { new TuioPoint(100 + id, 0.5f, 0.5f) };
                            for (int f = 0; f < framesEach; f++)
                            {
                                sender.SendFrame(points, "sender" + id);
                                if (f % 20 == 0) Thread.Sleep(1); // stay well below the OS receive buffer
                            }
                        }
                    });
                    threads.Add(t);
                    t.Start();
                }

                var messages = new List<OscMessage>();
                var watch = Stopwatch.StartNew();
                int expected = senders * framesEach * 4;
                while (messages.Count < expected && watch.ElapsedMilliseconds < 5000)
                {
                    listener.Drain(messages); // concurrently with the reader thread
                    Thread.Sleep(1);
                }
                foreach (Thread t in threads) t.Join();

                Assert.AreEqual(0, listener.DroppedMessages);
                Assert.AreEqual(0, listener.ParseErrors);
                Assert.AreEqual(expected, messages.Count, "loopback UDP: every message arrives exactly once");

                // Messages of one datagram are never interleaved with another: "source" is always followed by
                // that sender's own frame, and each sender's fseq goes 1, 2, 3, ...
                var lastFrame = new Dictionary<string, int>();
                string currentSource = null;
                foreach (OscMessage m in messages)
                {
                    string command = m.GetString(0);
                    if (command == "source") currentSource = m.GetString(1);
                    else if (command == "fseq")
                    {
                        Assert.IsTrue(m.TryGetInt(1, out int frame));
                        int previous = lastFrame.TryGetValue(currentSource, out int p) ? p : 0;
                        Assert.AreEqual(previous + 1, frame, $"{currentSource}: frames in order, none missing");
                        lastFrame[currentSource] = frame;
                    }
                }
            }
        }

        [Test]
        public void Sender_UnknownHost_ThrowsInConstructor_NotEveryFrame()
        {
            Assert.Throws<SocketException>(() => new TuioUdpSender("no-such-host.invalid", 3333));
        }

        [Test]
        public void ParseError_IsCounted_AndReceivingContinues()
        {
            using (var listener = StartListener())
            using (var raw = new UdpClient())
            using (var sender = new TuioUdpSender("127.0.0.1", listener.Port))
            {
                byte[] garbage = { (byte)'#', 1, 2, 3, 4, 5, 6, 7 };
                raw.Send(garbage, garbage.Length, "127.0.0.1", listener.Port);
                sender.SendFrame(new List<TuioPoint> { new TuioPoint(1, 0.5f, 0.5f) });
                List<OscMessage> messages = Collect(listener, 4);
                Assert.AreEqual(4, messages.Count, "the good packet after the bad one still arrives");
                Assert.AreEqual(1, listener.ParseErrors);
                Assert.IsTrue(listener.IsRunning);
            }
        }
    }
}
