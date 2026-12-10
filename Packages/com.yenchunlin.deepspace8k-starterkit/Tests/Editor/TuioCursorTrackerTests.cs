// Deep Space 8K Unity Starter Kit — tests for TUIO enter / update / exit handling.

using System.Collections.Generic;
using DeepSpaceKit.Osc;
using DeepSpaceKit.Tuio;
using NUnit.Framework;

namespace DeepSpaceKit.Tests
{
    public class TuioCursorTrackerTests
    {
        TuioCursorTracker tracker;
        List<string> events;

        [SetUp]
        public void SetUp()
        {
            tracker = new TuioCursorTracker();
            events = new List<string>();
            tracker.Added += c => events.Add($"+{c.id}");
            tracker.Updated += c => events.Add($"~{c.id}");
            tracker.Removed += c => events.Add($"-{c.id}");
        }

        void Frame(double time, params (int id, float x, float y)[] people)
        {
            var points = new List<TuioPoint>();
            foreach (var p in people) points.Add(new TuioPoint(p.id, p.x, p.y));
            foreach (OscMessage m in TuioFrameBuilder.BuildMessages(points, 1)) tracker.Process(m, time);
        }

        [Test]
        public void FirstFrame_AddsCursor_WithPosition()
        {
            Frame(0, (5, 0.2f, 0.8f));
            CollectionAssert.AreEqual(new[] { "+5" }, events);
            Assert.IsTrue(tracker.TryGet(5, out var c));
            Assert.AreEqual(0.2f, c.x, 1e-6f);
            Assert.AreEqual(0.8f, c.y, 1e-6f);
        }

        [Test]
        public void WaitForPosition_AliveAlone_DoesNotAdd()
        {
            tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "alive", 9), 0);
            Assert.AreEqual(0, tracker.ActiveCursorCount);
            tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "set", 9, 0.5f, 0.5f, 0f, 0f, 0f), 0);
            CollectionAssert.AreEqual(new[] { "+9" }, events);
        }

        [Test]
        public void NoWaitForPosition_AliveAlone_AddsAtCentre()
        {
            tracker.waitForCursorPosition = false;
            tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "alive", 9), 0);
            Assert.IsTrue(tracker.TryGet(9, out var c));
            Assert.AreEqual(0.5f, c.x);
        }

        /// <summary>The enter / exit scenario: A enters, B enters, A leaves, B leaves.</summary>
        [Test]
        public void EnterExitScenario_RaisesEventsInOrder()
        {
            Frame(0.0, (1, 0.2f, 0.5f));                     // A enters
            Frame(0.1, (1, 0.25f, 0.5f), (2, 0.8f, 0.5f));   // A moves, B enters
            Frame(0.2, (2, 0.75f, 0.5f));                    // A leaves, B moves
            Frame(0.3);                                      // B leaves
            CollectionAssert.AreEqual(new[] { "+1", "~1", "+2", "-1", "~2", "-2" }, events);
            Assert.AreEqual(0, tracker.ActiveCursorCount);
        }

        [Test]
        public void IdReused_AfterRemoval_IsAddedAgain()
        {
            Frame(0, (3, 0.1f, 0.1f));
            Frame(1);
            Frame(2, (3, 0.9f, 0.9f));
            CollectionAssert.AreEqual(new[] { "+3", "-3", "+3" }, events);
        }

        [Test]
        public void StaleCursor_RemovedOnlyAfterTimeout()
        {
            tracker.staleCursorTimeout = 3f;
            Frame(0, (4, 0.5f, 0.5f));
            tracker.RemoveStaleCursors(2.9);
            Assert.AreEqual(1, tracker.ActiveCursorCount, "not yet stale");
            tracker.RemoveStaleCursors(3.1);
            Assert.AreEqual(0, tracker.ActiveCursorCount);
            Assert.AreEqual("-4", events[events.Count - 1]);
        }

        [Test]
        public void StaleTimeoutZero_NeverRemoves()
        {
            tracker.staleCursorTimeout = 0f;
            Frame(0, (4, 0.5f, 0.5f));
            tracker.RemoveStaleCursors(1000);
            Assert.AreEqual(1, tracker.ActiveCursorCount);
        }

        [Test]
        public void MalformedMessages_AreIgnored_AndCounted()
        {
            Assert.DoesNotThrow(() =>
            {
                tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress), 0);                      // empty
                tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "set", 1), 0);            // too short
                tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "set", "x", 0.1f, 0.2f), 0); // id not an int
                tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "set", 1, float.NaN, 0.2f), 0);
                tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "alive", "nope", 2.5f), 0);
            });
            Assert.AreEqual(0, tracker.ActiveCursorCount);
            Assert.GreaterOrEqual(tracker.MalformedMessages, 4);
        }

        [Test]
        public void IntegerCoordinates_AreAccepted()
        {
            tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "set", 1, 1, 0), 0);
            Assert.IsTrue(tracker.TryGet(1, out var c));
            Assert.AreEqual(1f, c.x);
        }

        [Test]
        public void VelocityAndAcceleration_AreKept()
        {
            tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "set", 1, 0.5f, 0.5f, 0.1f, -0.2f, 0.3f), 0);
            Assert.IsTrue(tracker.TryGet(1, out var c));
            Assert.AreEqual(0.1f, c.velocityX, 1e-6f);
            Assert.AreEqual(-0.2f, c.velocityY, 1e-6f);
            Assert.AreEqual(0.3f, c.acceleration, 1e-6f);
        }

        [Test]
        public void OtherAddresses_AreIgnored()
        {
            Assert.IsFalse(tracker.Process(new OscMessage("/tuio/2Dobj", "set", 1, 0.5f, 0.5f), 0));
            Assert.AreEqual(0, tracker.ActiveCursorCount);
        }

        [Test]
        public void TwentyPeople_AllTracked_FrameNumberKept()
        {
            var people = new (int, float, float)[20];
            for (int i = 0; i < 20; i++) people[i] = (i + 1, i / 20f, 0.5f);
            Frame(0, people);
            Assert.AreEqual(20, tracker.ActiveCursorCount);
            Assert.AreEqual(1, tracker.LastFrame);
        }

        [Test]
        public void ThrowingListener_DoesNotBreakRemoval()
        {
            tracker.Removed += c => throw new System.Exception("listener bug");
            Frame(0, (1, 0.5f, 0.5f), (2, 0.5f, 0.5f));
            // the tracker logs each listener exception (two cursors -> two logs) and carries on
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Exception, new System.Text.RegularExpressions.Regex("listener bug"));
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Exception, new System.Text.RegularExpressions.Regex("listener bug"));
            Frame(1);
            Assert.AreEqual(0, tracker.ActiveCursorCount);
        }

        // ---------------------------------------------------------------- added in the core-tests review

        static OscMessage Fseq(int frame) => new OscMessage(TuioCursorTracker.CursorAddress, "fseq", frame);

        [Test]
        public void Fseq_GapsLateFramesAndRestarts_AreCounted()
        {
            tracker.Process(Fseq(1000), 0);
            tracker.Process(Fseq(1001), 0);
            tracker.Process(Fseq(1004), 0);    // 1002 and 1003 were lost
            Assert.AreEqual(2, tracker.MissedFrames);
            tracker.Process(Fseq(1003), 0);    // late packet
            tracker.Process(Fseq(1004), 0);    // repeated packet
            Assert.AreEqual(2, tracker.LateOrRepeatedFrames);
            Assert.AreEqual(1004, tracker.LastFrame, "the newest frame number is kept");
            tracker.Process(Fseq(1), 0);       // jumped back by more than 100 frames: tracker restarted
            Assert.AreEqual(1, tracker.FrameSequenceResets);
            Assert.AreEqual(1, tracker.LastFrame);
            tracker.Process(Fseq(-1), 0);      // TUIO "no frame number"
            Assert.AreEqual(1, tracker.LastFrame);
            Assert.AreEqual(2, tracker.MissedFrames);
        }

        [Test]
        public void LateFrame_IsStillApplied_PositionFollowsArrivalOrder()
        {
            // Documented behaviour: messages are applied in arrival order (Yenchun Lin's design); late frames are only counted.
            Frame(0, (1, 0.2f, 0.5f));
            tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "set", 1, 0.3f, 0.5f, 0f, 0f, 0f), 0.1);
            Assert.IsTrue(tracker.TryGet(1, out var c));
            Assert.AreEqual(0.3f, c.x, 1e-6f);
        }

        [Test]
        public void SetForKnownId_BeforeAlive_IsAnUpdate_NotASecondAdd()
        {
            Frame(0, (7, 0.5f, 0.5f));
            tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "set", 7, 0.6f, 0.5f, 0f, 0f, 0f), 0.1);
            tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "alive", 7, 7), 0.1); // duplicate id in alive
            CollectionAssert.AreEqual(new[] { "+7", "~7" }, events);
            Assert.AreEqual(1, tracker.ActiveCursorCount);
        }

        [Test]
        public void AliveMention_RefreshesStaleTimer()
        {
            tracker.staleCursorTimeout = 1f;
            Frame(0, (4, 0.5f, 0.5f));
            tracker.Process(new OscMessage(TuioCursorTracker.CursorAddress, "alive", 4), 0.9); // standing still: alive only, no set
            tracker.RemoveStaleCursors(1.5);
            Assert.AreEqual(1, tracker.ActiveCursorCount, "mentioned in alive at 0.9 s, so not stale at 1.5 s");
            tracker.RemoveStaleCursors(2.0);
            Assert.AreEqual(0, tracker.ActiveCursorCount);
        }

        [Test]
        public void SourceName_IsKept()
        {
            Frame(0, (1, 0.5f, 0.5f));
            Assert.AreEqual("DeepSpaceKit", tracker.LastSource);
        }

        [Test]
        public void Clear_RemovesEveryone_WithEvents()
        {
            Frame(0, (1, 0.5f, 0.5f), (2, 0.5f, 0.5f));
            tracker.Clear();
            Assert.AreEqual(0, tracker.ActiveCursorCount);
            CollectionAssert.AreEquivalent(new[] { "+1", "+2", "-1", "-2" }, events);
        }
    }
}
