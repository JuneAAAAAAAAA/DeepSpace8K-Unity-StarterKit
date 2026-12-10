// Deep Space 8K Unity Starter Kit — tests for the TUIO test sender (TuioTestCrowd / TuioTestBroadcaster)
// and for the frame-rate independent smoothing used by DeepSpaceTracking.

using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using DeepSpaceKit.Osc;
using DeepSpaceKit.Tuio;
using NUnit.Framework;
using UnityEngine;

namespace DeepSpaceKit.Tests
{
    public class TuioTestCrowdTests
    {
        [Test]
        public void Crowd_HasRequestedCount_InsideTheFloor_AtWalkingSpeed()
        {
            var crowd = new TuioTestCrowd(30, seed: 7) { ChurnSeconds = 0f };
            var points = new List<TuioPoint>();
            for (int frame = 0; frame < 600; frame++) // 10 s at 60 fps
            {
                crowd.Step(1f / 60f);
                crowd.FillPoints(points);
                Assert.AreEqual(30, points.Count);
                foreach (TuioPoint p in points)
                {
                    Assert.That(p.X, Is.InRange(0f, 1f));
                    Assert.That(p.Y, Is.InRange(0f, 1f));
                    // TUIO velocity back to metres per second on the 16 m x 9 m floor
                    float speed = new Vector2(p.VelocityX * 16f, p.VelocityY * 9f).magnitude;
                    Assert.That(speed, Is.LessThanOrEqualTo(crowd.MaxSpeed + 1e-3f));
                }
            }
        }

        [Test]
        public void Crowd_Churn_ReplacesOldestPerson_WithANewId_IdsNeverReused()
        {
            var crowd = new TuioTestCrowd(5, seed: 1) { ChurnSeconds = 1f };
            var points = new List<TuioPoint>();
            var seen = new HashSet<int>();
            var gone = new HashSet<int>();
            var previous = new HashSet<int>();
            for (int frame = 0; frame < 630; frame++) // 10.5 s at 60 fps
            {
                crowd.Step(1f / 60f);
                crowd.FillPoints(points);
                var now = new HashSet<int>();
                foreach (TuioPoint p in points)
                {
                    Assert.IsFalse(gone.Contains(p.Id), "an id that left never comes back");
                    now.Add(p.Id);
                    seen.Add(p.Id);
                }
                foreach (int id in previous) if (!now.Contains(id)) gone.Add(id);
                previous = now;
                Assert.AreEqual(5, points.Count);
            }
            Assert.AreEqual(5 + 10, seen.Count, "one new person per second for 10 s");
            Assert.AreEqual(15, crowd.TotalPeople);
        }

        [Test]
        public void Crowd_SameSeed_SameWalks()
        {
            var a = new TuioTestCrowd(10, seed: 3);
            var b = new TuioTestCrowd(10, seed: 3);
            var pa = new List<TuioPoint>();
            var pb = new List<TuioPoint>();
            for (int i = 0; i < 100; i++) { a.Step(0.02f); b.Step(0.02f); }
            a.FillPoints(pa);
            b.FillPoints(pb);
            for (int i = 0; i < 10; i++) Assert.AreEqual(pa[i].X, pb[i].X);
        }

        [Test]
        public void Crowd_SetCount_AddsAndRemoves()
        {
            var crowd = new TuioTestCrowd(3);
            crowd.SetCount(8);
            Assert.AreEqual(8, crowd.Count);
            crowd.SetCount(2);
            Assert.AreEqual(2, crowd.Count);
            crowd.SetCount(-5);
            Assert.AreEqual(0, crowd.Count);
        }

        /// <summary>The broadcaster sends real-tracker-style bundles at the requested rate over loopback UDP.</summary>
        [Test]
        public void Broadcaster_SendsRealTrackerBundles_AtTheRequestedRate()
        {
            using (var listener = new OscUdpListener(0))
            {
                Assert.IsTrue(listener.Start(), listener.LastError);
                var tracker = new TuioCursorTracker();
                var messages = new List<OscMessage>();

                using (var broadcaster = new TuioTestBroadcaster("127.0.0.1", listener.Port, people: 30, framesPerSecond: 60))
                {
                    Assert.IsTrue(broadcaster.Start(), broadcaster.LastError);
                    var watch = Stopwatch.StartNew();
                    while (watch.ElapsedMilliseconds < 1500)
                    {
                        listener.Drain(messages);
                        Thread.Sleep(10);
                    }
                    broadcaster.Stop();
                    Thread.Sleep(50);
                    listener.Drain(messages);

                    Assert.AreEqual(0, broadcaster.SendErrors, broadcaster.LastError);
                    Assert.Greater(broadcaster.LargestPacketBytes, 512 * 3, "30 people: far beyond Bubble Tea's old 512-byte limit");
                    // 1.5 s at 60 fps = 90 frames; allow for coarse Windows timers and a slow test machine
                    Assert.That(broadcaster.FramesSent, Is.InRange(60, 100));
                    Assert.AreEqual(broadcaster.FramesSent, listener.PacketsReceived, "loopback: every frame arrived");
                }

                foreach (OscMessage m in messages) tracker.Process(m, 0);
                Assert.AreEqual(30, tracker.ActiveCursorCount);
                Assert.AreEqual(0, tracker.MissedFrames);
                Assert.AreEqual(0, listener.ParseErrors);
                Assert.AreEqual("DeepSpaceKit TUIO Test Sender", tracker.LastSource);
            }
        }

        [Test]
        public void Broadcaster_UnknownHost_StartReturnsFalse()
        {
            using (var b = new TuioTestBroadcaster("no-such-host.invalid", 3333, 5))
            {
                Assert.IsFalse(b.Start());
                StringAssert.Contains("no-such-host.invalid", b.LastError);
            }
        }
    }

    public class SmoothingTests
    {
        /// <summary>Frame-rate independence: 1 frame at 30 fps moves the value exactly as far as 10 frames at 300 fps.</summary>
        [TestCase(0.1f)]
        [TestCase(0.5f)]
        public void SmoothingFactor_IsFrameRateIndependent(float seconds)
        {
            float oneBigStep = DeepSpaceTracking.SmoothingFactor(1f / 30f, seconds);

            float remaining = 1f; // distance still to go
            for (int i = 0; i < 10; i++) remaining *= 1f - DeepSpaceTracking.SmoothingFactor(1f / 300f, seconds);

            Assert.AreEqual(oneBigStep, 1f - remaining, 1e-5f);
        }

        [Test]
        public void SmoothingFactor_TimeConstant_Is63Percent()
        {
            Assert.AreEqual(1f - Mathf.Exp(-1f), DeepSpaceTracking.SmoothingFactor(0.2f, 0.2f), 1e-6f);
            Assert.AreEqual(1f, DeepSpaceTracking.SmoothingFactor(0.016f, 0f), "0 s = raw data");
            Assert.AreEqual(0f, DeepSpaceTracking.SmoothingFactor(0f, 0.1f), "no time passed = no change");
        }
    }
}
