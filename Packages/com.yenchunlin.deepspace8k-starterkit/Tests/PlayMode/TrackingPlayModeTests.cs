// Deep Space 8K Unity Starter Kit — Play Mode tests for DeepSpaceTracking (participants, events, values, network)
// and for the simulator scenarios. All results here are SIMULATOR / LOOPBACK results on a laptop, not on-site results.
//
// Isolation rules (so the tests pass in any order and next to other Unity instances):
//   * every test starts in a fresh empty scene (no example rig left over from a scene test);
//   * the tracking component never opens port 3333: it is simulator-only, or opens port 0 (a free port picked
//     by the operating system) for the network tests;
//   * Time.timeScale is reset after every test.

using System.Collections;
using System.Collections.Generic;
using DeepSpaceKit.Osc;
using DeepSpaceKit.Tuio;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DeepSpaceKit.Tests
{
    public class TrackingPlayModeTests
    {
        GameObject go;
        DeepSpaceTracking tracking;
        readonly List<string> events = new List<string>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Debug.Log($"[KitTest] start {TestContext.CurrentContext.Test.Name}");
            events.Clear();
            yield return PlayModeTestUtil.LoadEmptyScene();
            Assert.IsNull(DeepSpace.Tracking, "no tracking component left over from an earlier test");
            Assert.IsNull(DeepSpace.Rig, "no rig left over from an earlier test");

            go = new GameObject("Test Tracking");
            tracking = go.AddComponent<DeepSpaceTracking>();
            tracking.ListenForTuio = false; // simulator only; the network tests open port 0 themselves
            tracking.ParticipantEntered += p => events.Add($"+{p.Id}");
            tracking.ParticipantExited += p => events.Add($"-{p.Id}");
            yield return null; // Start() runs (reads the default settings: smoothing 0.1 s)
            tracking.smoothingSeconds = 0f;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Object.Destroy(go);
            yield return null;
            Assert.IsNull(DeepSpace.Tracking, "the static instance is cleared when the component is destroyed");
        }

        static TuioPoint AtMetres(int id, Vector2 floor)
        {
            Vector2 t = DeepSpaceMapping.Default.FloorToTracking(floor);
            return new TuioPoint(id, t.x, t.y);
        }

        static int Sim(int id) => DeepSpaceTracking.SimulatorParticipantId(id); // simulated people: -1, -2 …

        [UnityTest]
        public IEnumerator NoPortIsOpened_WhenListeningIsOff()
        {
            yield return null;
            Assert.IsNull(tracking.Listener);
            StringAssert.Contains("simulator only", tracking.Status);
        }

        [UnityTest]
        public IEnumerator SimulatorFrames_CreateAndRemoveParticipants_WithEvents()
        {
            tracking.SubmitSimulatorFrame(new List<TuioPoint> { AtMetres(1, new Vector2(-2f, 1f)) });
            yield return null;
            Assert.AreEqual(1, tracking.Count);
            Participant a = tracking.Participants[0];
            Assert.AreEqual(Sim(1), a.Id);
            Assert.AreEqual(ParticipantSource.Simulator, a.Source);
            Assert.AreEqual(-2f, a.FloorPosition.x, 1e-3f);
            Assert.AreEqual(1f, a.FloorPosition.y, 1e-3f);
            Assert.AreEqual(3.5f, a.DistanceToWall, 1e-3f);
            Assert.IsTrue(tracking.TryGetParticipant(Sim(1), out Participant found));
            Assert.AreSame(a, found);

            tracking.SubmitSimulatorFrame(new List<TuioPoint> { AtMetres(1, new Vector2(-2f, 1f)), AtMetres(2, new Vector2(3f, 0f)) });
            yield return null;
            tracking.SubmitSimulatorFrame(new List<TuioPoint> { AtMetres(2, new Vector2(3f, 0f)) });
            yield return null;
            Assert.IsFalse(a.IsActive);
            tracking.SubmitSimulatorFrame(new List<TuioPoint>());
            yield return null;

            CollectionAssert.AreEqual(new[] { $"+{Sim(1)}", $"+{Sim(2)}", $"-{Sim(1)}", $"-{Sim(2)}" }, events);
            Assert.AreEqual(2, tracking.TotalParticipantsSeen);
            Assert.AreEqual(2, tracking.MaxSimultaneous);
        }

        /// <summary>Speed in m/s and heading in degrees for the four main directions (0 = towards the wall, 90 = right).</summary>
        [UnityTest]
        public IEnumerator Walking_OneMetrePerSecond_GivesSpeedAndHeading(
            [Values(0f, 90f, 180f, -90f)] float heading)
        {
            Vector2 direction = new Vector2(Mathf.Sin(heading * Mathf.Deg2Rad), Mathf.Cos(heading * Mathf.Deg2Rad));
            Vector2 start = -direction * 1.5f; // start 1.5 m before the floor centre, walk for 1.5 s, end at the centre
            float t0 = Time.unscaledTime;      // unscaled: the tracking uses unscaled time too
            while (Time.unscaledTime - t0 < 1.5f)
            {
                Vector2 position = start + direction * (Time.unscaledTime - t0) * 1f; // 1 m/s
                tracking.SubmitSimulatorFrame(new List<TuioPoint> { AtMetres(1, position) });
                yield return null;
            }
            Participant p = tracking.Participants[0];
            Assert.AreEqual(1f, p.Speed, 0.15f, "speed in m/s");
            Assert.AreEqual(direction.x, p.Direction.x, 0.05f);
            Assert.AreEqual(direction.y, p.Direction.y, 0.05f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(heading, p.HeadingDegrees), 5f, "heading in degrees");
            Assert.AreEqual(1.5f, p.DistanceTravelled, 0.2f);
        }

        [UnityTest]
        public IEnumerator Smoothing_ReachesTheTarget_AndStandingStillKeepsDirection()
        {
            tracking.smoothingSeconds = 0.1f;
            tracking.directionMinSpeed = 0f; // edge case: used to divide by zero (NaN direction) when standing still
            tracking.SubmitSimulatorFrame(new List<TuioPoint> { AtMetres(1, new Vector2(0f, 0f)) });
            yield return null;
            tracking.SubmitSimulatorFrame(new List<TuioPoint> { AtMetres(1, new Vector2(2f, 0f)) }); // a 2 m jump to the right
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 0.1f) yield return null;
            Participant p = tracking.Participants[0];
            Assert.That(p.FloorPosition.x, Is.InRange(0.9f, 1.75f), "after one smoothing time: about 63% of the way");
            Assert.AreEqual(2f, p.RawFloorPosition.x, 1e-3f, "the raw position is not smoothed");

            while (Time.unscaledTime - t0 < 1.5f) yield return null;
            Assert.AreEqual(2f, p.FloorPosition.x, 0.01f, "arrives after a few smoothing times");
            Assert.IsFalse(float.IsNaN(p.Direction.x) || float.IsNaN(p.Direction.y), "direction is never NaN");
            Assert.AreEqual(1f, p.Direction.magnitude, 1e-3f);
            Assert.AreEqual(90f, p.HeadingDegrees, 5f, "standing still keeps the last direction (moved to the right)");
        }

        [UnityTest]
        public IEnumerator Capacity_Limit_IgnoresExtraPeople_AndAdmitsThemWhenThereIsRoom()
        {
            tracking.maxParticipants = 5;
            var points = new List<TuioPoint>();
            for (int i = 0; i < 10; i++) points.Add(AtMetres(i + 1, new Vector2(i - 5f, 0f)));
            tracking.SubmitSimulatorFrame(points);
            yield return null;
            Assert.AreEqual(5, tracking.Count);
            Assert.AreEqual(5, tracking.IgnoredOverCapacity);

            points.RemoveRange(0, 3); // three of the tracked people leave
            tracking.SubmitSimulatorFrame(points);
            yield return null;
            Assert.AreEqual(5, tracking.Count, "three waiting people are admitted");
            Assert.AreEqual(5, tracking.IgnoredOverCapacity, "the counter counts different people, not frames");
        }

        [UnityTest]
        public IEnumerator SimulatorIds_NeverCollide_WithTrackerIds()
        {
            tracking.OpenPort(0);
            Assert.IsNotNull(tracking.Listener, tracking.Status);
            // tracker session ids that equal the simulator's own id (1) and the old simulator scheme (1,000,000 + 1)
            using (var sender = new TuioUdpSender("127.0.0.1", tracking.ListeningPort))
            {
                tracking.SubmitSimulatorFrame(new List<TuioPoint> { AtMetres(1, new Vector2(-3f, 0f)) });
                for (int f = 0; f < 60 && tracking.Count < 3; f++)
                {
                    sender.SendFrame(new List<TuioPoint> { new TuioPoint(1, 0.8f, 0.5f), new TuioPoint(1000001, 0.6f, 0.5f) });
                    tracking.SubmitSimulatorFrame(new List<TuioPoint> { AtMetres(1, new Vector2(-3f, 0f)) });
                    yield return null;
                }
            }
            Assert.AreEqual(3, tracking.Count, "three different people");
            var ids = new HashSet<int>();
            foreach (Participant p in tracking.Participants) Assert.IsTrue(ids.Add(p.Id), $"Participant.Id {p.Id} is unique");
            Assert.IsTrue(tracking.TryGetParticipant(Sim(1), out Participant simulated));
            Assert.AreEqual(ParticipantSource.Simulator, simulated.Source);
            Assert.AreEqual(-1, simulated.Id, "simulated ids are negative");
            Assert.IsTrue(tracking.TryGetParticipant(1, out Participant tracked));
            Assert.AreEqual(ParticipantSource.Tracking, tracked.Source, "tracker ids are used as they are");
        }

        /// <summary>
        /// What Ctrl + T does: two test people arrive through the app's own port as tracking data, walk for
        /// about 3 s, leave again, and the result says "received ✓" (LOOPBACK result on this computer).
        /// </summary>
        [UnityTest]
        public IEnumerator SelfTest_TwoTestPeopleArriveThroughTheOwnPort_ThenLeave()
        {
            tracking.OpenPort(0);
            Assert.IsNotNull(tracking.Listener, tracking.Status);
            tracking.StartSelfTest();
            Assert.IsTrue(tracking.SelfTest.IsRunning, tracking.SelfTest.Line);

            int most = 0;
            float waited = 0f;
            while (tracking.SelfTest.IsRunning && waited < 6f)
            {
                most = Mathf.Max(most, tracking.Count);
                if (tracking.Count > 0) Assert.AreEqual(ParticipantSource.Tracking, tracking.Participants[0].Source, "test people come in as tracking data");
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(TuioSelfTest.Outcome.Received, tracking.SelfTest.Result, tracking.SelfTest.Line);
            Assert.AreEqual(TuioSelfTest.People, most, "the two test people were on the floor");
            for (int f = 0; f < 30 && tracking.Count > 0; f++) yield return null;
            Assert.AreEqual(0, tracking.Count, "and left right after the test");
        }

        /// <summary>The full network path, like the real tracker: UDP bundles with a "set" per person.</summary>
        [UnityTest]
        public IEnumerator NetworkPath_25People_AllArrive_AndLeave()
        {
            tracking.OpenPort(0);
            Assert.IsNotNull(tracking.Listener, tracking.Status);

            var points = new List<TuioPoint>();
            for (int i = 0; i < 25; i++) points.Add(new TuioPoint(500 + i, (i + 0.5f) / 25f, 0.5f));

            using (var sender = new TuioUdpSender("127.0.0.1", tracking.ListeningPort))
            {
                for (int f = 0; f < 60 && tracking.Count < 25; f++)
                {
                    sender.SendFrame(points);
                    yield return null;
                }
                Assert.AreEqual(25, tracking.Count, "everyone arrives");
                Assert.Greater(tracking.Listener.LargestPacketBytes, 512, "bundle is larger than Bubble Tea's old 512-byte limit");
                Assert.AreEqual(0, tracking.Listener.ParseErrors);
                Assert.AreEqual(ParticipantSource.Tracking, tracking.Participants[0].Source);
                Assert.AreEqual(500, tracking.Participants[0].Id, "tracker ids are used as they are");

                for (int f = 0; f < 60 && tracking.Count > 0; f++)
                {
                    sender.SendFrame(new List<TuioPoint>());
                    yield return null;
                }
                Assert.AreEqual(0, tracking.Count, "everyone leaves");
            }
        }

        [UnityTest]
        public IEnumerator PortChange_AtRuntime_ClosesOldPort_AndReceivesOnTheNewOne()
        {
            tracking.OpenPort(0);
            int oldPort = tracking.ListeningPort;
            using (var oldSender = new TuioUdpSender("127.0.0.1", oldPort))
            {
                for (int f = 0; f < 10; f++) { oldSender.SendFrame(new List<TuioPoint>()); yield return null; }
            }
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 1.1f) yield return null; // let the packets/s counter run once

            // pick a free port while the old one is still open, so it is guaranteed to be a different port
            int wanted;
            using (var temp = new OscUdpListener(0)) { Assert.IsTrue(temp.Start()); wanted = temp.Port; }
            tracking.OpenPort(wanted);
            int newPort = tracking.ListeningPort;
            Assert.AreEqual(wanted, newPort);
            Assert.IsNotNull(tracking.Listener, tracking.Status);
            Assert.AreEqual(0f, tracking.PacketsPerSecond, "rate restarts with the new port (used to go negative)");

            using (var probe = new OscUdpListener(oldPort))
                Assert.IsTrue(probe.Start(), "the old port was released: " + probe.LastError);

            using (var sender = new TuioUdpSender("127.0.0.1", newPort))
            {
                for (int f = 0; f < 60 && tracking.Count < 1; f++)
                {
                    sender.SendFrame(new List<TuioPoint> { new TuioPoint(1, 0.5f, 0.5f) });
                    yield return null;
                }
            }
            Assert.AreEqual(1, tracking.Count);
            t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 1.1f) yield return null;
            Assert.GreaterOrEqual(tracking.PacketsPerSecond, 0f);
        }

        /// <summary>
        /// The port is busy when the app starts (another program has it) and becomes free later:
        /// the kit tries again every 2 s and then receives tracking data without a restart (LOOPBACK result).
        /// </summary>
        [UnityTest]
        public IEnumerator BusyPort_IsTriedAgain_AndReceivesOnceItIsFree()
        {
            int busyPort;
            using (var otherProgram = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0)))
            {
                busyPort = ((System.Net.IPEndPoint)otherProgram.Client.LocalEndPoint).Port;
                tracking.OpenPort(busyPort); // fails: the "other program" has the port (a warning, not an error)
                Assert.IsNull(tracking.Listener, "the port is busy, so it cannot be open yet");
                Assert.AreEqual(busyPort, tracking.ListeningPort);
                yield return null;
            } // the other program closes: the port is free now

            float waited = 0f;
            while (tracking.Listener == null && waited < 5f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.IsNotNull(tracking.Listener, "the port was tried again: " + tracking.Status);
            Assert.AreEqual(busyPort, tracking.ListeningPort, "the same port as before");

            using (var sender = new TuioUdpSender("127.0.0.1", busyPort))
            {
                for (int f = 0; f < 60 && tracking.Count < 1; f++)
                {
                    sender.SendFrame(new List<TuioPoint> { new TuioPoint(1, 0.5f, 0.5f) });
                    yield return null;
                }
            }
            Assert.AreEqual(1, tracking.Count, "tracking data arrives after the retry");

            tracking.ClosePort();
            waited = 0f;
            while (waited < 2.5f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.IsNull(tracking.Listener, "ClosePort stops the retries");
        }

        /// <summary>
        /// Disabling the tracking closes its port (also what happens before Unity reloads scripts while
        /// playing), enabling it opens the same port again.
        /// </summary>
        [UnityTest]
        public IEnumerator DisableEnable_ClosesThePort_AndOpensItAgain()
        {
            tracking.OpenPort(0);
            int port = tracking.ListeningPort;
            Assert.IsNotNull(tracking.Listener, tracking.Status);

            tracking.enabled = false;
            Assert.IsNull(tracking.Listener, "port closed while disabled");
            using (var probe = new OscUdpListener(port)) Assert.IsTrue(probe.Start(), "the port is free: " + probe.LastError);
            yield return null;

            tracking.enabled = true;
            Assert.IsNotNull(tracking.Listener, "port open again");
            Assert.AreEqual(port, tracking.ListeningPort);
            Assert.AreSame(tracking, DeepSpace.Tracking);
            yield return null;
        }

        [UnityTest]
        public IEnumerator StaleTimeout_RemovesSilentNetworkCursor()
        {
            tracking.OpenPort(0);
            tracking.staleTimeoutSeconds = 0.5f;
            using (var sender = new TuioUdpSender("127.0.0.1", tracking.ListeningPort))
            {
                for (int f = 0; f < 60 && tracking.Count < 1; f++)
                {
                    sender.SendFrame(new List<TuioPoint> { new TuioPoint(1, 0.5f, 0.5f) });
                    yield return null;
                }
            }
            Assert.AreEqual(1, tracking.Count);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(1, tracking.Count, "not removed before the timeout");
            yield return new WaitForSecondsRealtime(0.6f); // the "no OSC packet" warning may appear: warnings do not fail tests
            Assert.AreEqual(0, tracking.Count, "removed after 0.5 s without data");
        }

        // ---------------------------------------------------------------- simulator scenarios (E, R)

        DeepSpaceSimulator AddSimulator()
        {
            var sim = go.AddComponent<DeepSpaceSimulator>();
            sim.mouseControl = false;
            sim.keyboardControl = false;
            sim.jitterCentimeters = 0f;
            return sim;
        }

        /// <summary>
        /// The mouse person from HoldMouseAt stays while the mouse is used (no button is held in a test run,
        /// and a real mouse person is removed as soon as the button is not held: no ghost after a missed mouse-up).
        /// </summary>
        [UnityTest]
        public IEnumerator MousePerson_FromHoldMouseAt_Stays_UntilClearAll()
        {
            DeepSpaceSimulator sim = AddSimulator();
            sim.mouseControl = true; // the real mouse code runs too; no button is held while the tests run
            yield return null;
            sim.HoldMouseAt(new Vector2(1f, 1f));
            for (int f = 0; f < 10; f++) yield return null;
            Assert.AreEqual(1, sim.SimulatedCount, "a scripted mouse person is not removed by \"button not held\"");
            Assert.AreEqual(1, tracking.Count);
            Assert.AreEqual(tracking.Participants[0].Id, sim.MousePersonId, "MousePersonId is the Participant.Id of the mouse person");
            Assert.Less(sim.MousePersonId, 0, "simulated people have negative ids");
            sim.ClearAll();
            yield return null;
            Assert.AreEqual(0, sim.SimulatedCount);
            Assert.AreEqual(DeepSpaceSimulator.NoMousePerson, sim.MousePersonId);
        }

        /// <summary>Key E: A enters, B enters, A leaves, B leaves (sped up 5x).</summary>
        [UnityTest]
        public IEnumerator Scenario_EnterExit_RaisesEventsInOrder()
        {
            DeepSpaceSimulator sim = AddSimulator();
            yield return null; // Start
            Time.timeScale = 5f;
            sim.StartEnterExitScenario();
            float t0 = Time.unscaledTime;
            while (!sim.LastAction.Contains("done") && Time.unscaledTime - t0 < 10f) yield return null;
            yield return null;

            StringAssert.Contains("done", sim.LastAction);
            CollectionAssert.AreEqual(new[] { $"+{Sim(1)}", $"+{Sim(2)}", $"-{Sim(1)}", $"-{Sim(2)}" }, events);
            Assert.AreEqual(0, tracking.Count);
        }

        /// <summary>Regression: after one very long frame all four steps are due at once and must run in order.</summary>
        [UnityTest]
        public IEnumerator Scenario_EnterExit_AfterALongFrame_LeavesNobodyBehind()
        {
            DeepSpaceSimulator sim = AddSimulator();
            yield return null;
            Time.timeScale = 100f;
            sim.StartEnterExitScenario();
            System.Threading.Thread.Sleep(400); // one long frame: 0.33 s (Time.maximumDeltaTime) x 100 = 33 s of scenario time
            for (int i = 0; i < 5; i++) yield return null;
            Time.timeScale = 1f;
            yield return null;
            Assert.AreEqual(0, sim.SimulatedCount, "A and B both left");
            Assert.AreEqual(0, tracking.Count);
        }

        /// <summary>StartCrowdTest: a crowd of 20 people.</summary>
        [UnityTest]
        public IEnumerator Scenario_Crowd20_AllTracked_ThenClear()
        {
            DeepSpaceSimulator sim = AddSimulator();
            yield return null;
            sim.StartCrowdTest(20);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(20, sim.SimulatedCount);
            Assert.AreEqual(20, tracking.Count);
            foreach (Participant p in tracking.Participants)
            {
                Assert.AreEqual(ParticipantSource.Simulator, p.Source);
                Assert.IsTrue(DeepSpaceMapping.Default.IsOnFloor(p.FloorPosition), $"{p} is on the floor");
            }

            sim.ClearAll();
            yield return null;
            yield return null;
            Assert.AreEqual(0, tracking.Count);
        }
    }

    /// <summary>Helpers shared by the Play Mode tests.</summary>
    public static class PlayModeTestUtil
    {
        /// <summary>
        /// Creates a new empty scene and makes it active, then destroys everything from previous tests (an example rig,
        /// its tracking component, its open port) and unloads the scenes that are then empty.
        /// The test runner's own object (marked HideFlags.DontSave, in the "InitTestScene") must survive: unloading
        /// its scene would destroy it and the test run would hang forever without any error. That is what happened
        /// to the first version of these tests (the PlayMode run "never finished").
        /// </summary>
        public static IEnumerator LoadEmptyScene()
        {
            Scene empty = SceneManager.CreateScene("Kit Test " + System.Guid.NewGuid());
            SceneManager.SetActiveScene(empty);

            var emptyScenes = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (s == empty || !s.isLoaded) continue;
                bool holdsTestRunner = false;
                foreach (GameObject root in s.GetRootGameObjects())
                {
                    if ((root.hideFlags & HideFlags.DontSave) != 0) holdsTestRunner = true;
                    else Object.Destroy(root);
                }
                if (!holdsTestRunner) emptyScenes.Add(s);
            }
            yield return null; // Object.Destroy happens at the end of the frame (OnDestroy clears the static instances)

            foreach (Scene s in emptyScenes)
                if (s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
        }
    }
}
