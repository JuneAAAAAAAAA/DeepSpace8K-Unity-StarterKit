// Deep Space 8K Unity Starter Kit — tests for the technician's self-test (Ctrl + T, TuioSelfTest).
// Real UDP on this computer: the listener opens port 0 (a free port chosen by the operating system), so the tests
// never collide with a running tracker or a Unity scene on 3333.

using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using DeepSpaceKit.Osc;
using DeepSpaceKit.Tuio;
using NUnit.Framework;

namespace DeepSpaceKit.Tests
{
    public class SelfTestTests
    {
        /// <summary>
        /// Runs the self-test like DeepSpaceTracking does, in steps of 1/60 s: read what arrived into the tracker, then Step.
        /// Returns after the test ended (or 6 s). <paramref name="removed"/> = test people who left the tracker again.
        /// </summary>
        static void RunToEnd(TuioSelfTest test, OscUdpListener listener, TuioCursorTracker tracker, out int seen, out int removed)
        {
            var inbox = new List<OscMessage>();
            int seenCount = 0, removedCount = 0;
            tracker.Added += c => seenCount++;
            tracker.Removed += c => removedCount++;
            double now = 0;
            for (int frame = 0; frame < 360 && test.IsRunning; frame++)
            {
                inbox.Clear();
                listener?.Drain(inbox);
                foreach (OscMessage m in inbox) tracker.Process(m, now);
                test.Step(1f / 60f, listener, tracker);
                now += 1.0 / 60.0;
                Thread.Sleep(2);
            }
            // the empty goodbye frame is read in the next frame
            Thread.Sleep(50);
            inbox.Clear();
            listener?.Drain(inbox);
            foreach (OscMessage m in inbox) tracker.Process(m, now);
            seen = seenCount;
            removed = removedCount;
        }

        [Test]
        public void SelfTest_OnAnOpenPort_ReportsReceived_AndTheTestPeopleLeaveAfterwards()
        {
            using (var listener = new OscUdpListener(0))
            using (var test = new TuioSelfTest())
            {
                Assert.IsTrue(listener.Start(), listener.LastError);
                var tracker = new TuioCursorTracker();
                test.Begin(listener, listener.Port);
                Assert.IsTrue(test.IsRunning, test.Line);
                StringAssert.StartsWith("Self-test: sending 2 test people", test.Line);

                RunToEnd(test, listener, tracker, out int seen, out int removed);
                Assert.AreEqual(TuioSelfTest.Outcome.Received, test.Result, test.Line);
                StringAssert.StartsWith("Self-test: received ✓", test.Line);
                Assert.IsTrue(test.IsGoodNews);
                Assert.Greater(test.FramesSent, 100, "about 3 s of frames were sent");
                Assert.AreEqual(TuioSelfTest.People, seen, "exactly the two test people arrived");
                Assert.AreEqual(TuioSelfTest.People, removed, "and both left at the end");
                Assert.AreEqual(0, tracker.ActiveCursorCount);
            }
        }

        [Test]
        public void SelfTest_WhenNothingListensOnThePort_ReportsNothingReceived()
        {
            // a port that is surely closed: open one, remember its number, close it again
            int closedPort;
            using (var probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0))) closedPort = ((IPEndPoint)probe.Client.LocalEndPoint).Port;

            // the app's listener is running, but on another port than the one the test sends to (= a wrong port setting)
            using (var listener = new OscUdpListener(0))
            using (var test = new TuioSelfTest())
            {
                Assert.IsTrue(listener.Start(), listener.LastError);
                var tracker = new TuioCursorTracker();
                test.Begin(listener, closedPort);
                RunToEnd(test, listener, tracker, out int seen, out _);
                Assert.AreEqual(TuioSelfTest.Outcome.NothingReceived, test.Result, test.Line);
                StringAssert.StartsWith($"Self-test: nothing received on port {closedPort}", test.Line);
                Assert.IsFalse(test.IsGoodNews);
                Assert.AreEqual(0, seen);
            }
        }

        [Test]
        public void SelfTest_WithoutAListener_SaysThePortIsNotOpen()
        {
            using (var test = new TuioSelfTest())
            {
                test.Begin(null, 3333);
                Assert.AreEqual(TuioSelfTest.Outcome.NotListening, test.Result);
                Assert.IsFalse(test.IsRunning);
                StringAssert.Contains("not listening on port 3333", test.Line);
            }
        }

        [Test]
        public void SelfTest_DoesNotStart_WhileTrackingDataIsArriving()
        {
            using (var listener = new OscUdpListener(0))
            using (var test = new TuioSelfTest())
            {
                Assert.IsTrue(listener.Start(), listener.LastError);
                // a "real tracker" sends one frame just now
                using (var tracker = new TuioUdpSender("127.0.0.1", listener.Port))
                    Assert.IsTrue(tracker.SendFrame(new List<TuioPoint> { new TuioPoint(5, 0.5f, 0.5f) }, "Real tracker"));
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (listener.SecondsSinceLastPacket < 0f && watch.ElapsedMilliseconds < 2000) Thread.Sleep(5);

                test.Begin(listener, listener.Port);
                Assert.AreEqual(TuioSelfTest.Outcome.RealDataArriving, test.Result, test.Line);
                Assert.IsFalse(test.IsRunning, "no test frames are mixed into real data");
                Assert.IsTrue(test.IsGoodNews);
            }
        }

        [Test]
        public void Describe_GivesTheSentenceForEveryResult()
        {
            Assert.AreEqual("", TuioSelfTest.Describe(TuioSelfTest.Outcome.NotRun, 3333));
            Assert.AreEqual("Self-test: received ✓ — the app works; if real tracking still does not arrive, check firewall / network / tracker address",
                TuioSelfTest.Describe(TuioSelfTest.Outcome.Received, 3333));
            Assert.AreEqual("Self-test: nothing received on port 3333 — check the port setting, or the port is used by another program",
                TuioSelfTest.Describe(TuioSelfTest.Outcome.NothingReceived, 3333));
        }
    }
}
