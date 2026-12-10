// Deep Space 8K Unity Starter Kit — stress / performance check: 30 and 60 simulated people sent as real-tracker-style
// TUIO bundles over loopback UDP (60 frames per second) into a running example scene.
//
// SIMULATOR / LOOPBACK RESULTS ON A LAPTOP — NOT ON-SITE RESULTS. They show that the kit's receive path
// (UDP thread -> OSC parser -> TUIO tracker -> participants -> example scene) keeps up with large crowds and
// large packets; they say nothing about the real tracker, the venue network or the venue computer.
//
// Each run appends one line to Logs/DeepSpaceKit-StressResults.txt (and the log).

using System.Collections;
using System.Collections.Generic;
using System.IO;
using DeepSpaceKit.Tuio;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DeepSpaceKit.Tests
{
    public class StressPlayModeTests
    {
        const float WarmUpSeconds = 2f;
        const float MeasureSeconds = 10f;
        const int FramesPerSecond = 60;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return PlayModeTestUtil.LoadEmptyScene();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator LoopbackCrowd_IntoExampleScene_NoLossNoErrors(
            [Values("03_FollowDots", "07_Connections")] string scene,
            [Values(30, 60)] int people)
        {
            Debug.Log($"[KitTest] start stress {scene} {people}");
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;

            DeepSpaceTracking tracking = DeepSpace.Tracking;
            Assert.IsNotNull(tracking);
            // only network data: switch the built-in simulator off and listen on a free port
            var sim = Object.FindFirstObjectByType<DeepSpaceSimulator>();
            if (sim != null) { sim.ClearAll(); yield return null; sim.enabled = false; }
            tracking.OpenPort(0);
            Assert.IsNotNull(tracking.Listener, tracking.Status);

            using (var broadcaster = new TuioTestBroadcaster("127.0.0.1", tracking.ListeningPort, people, FramesPerSecond) { ChurnSeconds = 5f })
            {
                Assert.IsTrue(broadcaster.Start(), broadcaster.LastError);

                float t0 = Time.unscaledTime;
                while (Time.unscaledTime - t0 < WarmUpSeconds) yield return null;

                // ---- measure
                var frameTimes = new List<float>(4096);
                int packetsAtStart = tracking.Listener.PacketsReceived;
                int minPeople = int.MaxValue, maxPeople = 0;
                t0 = Time.unscaledTime;
                while (Time.unscaledTime - t0 < MeasureSeconds)
                {
                    yield return null;
                    frameTimes.Add(Time.unscaledDeltaTime * 1000f);
                    minPeople = Mathf.Min(minPeople, tracking.Count);
                    maxPeople = Mathf.Max(maxPeople, tracking.Count);
                }
                float measured = Time.unscaledTime - t0;
                int packets = tracking.Listener.PacketsReceived - packetsAtStart;
                broadcaster.Stop();

                frameTimes.Sort();
                float average = 0f;
                foreach (float f in frameTimes) average += f;
                average /= frameTimes.Count;
                float p95 = frameTimes[Mathf.Min(frameTimes.Count - 1, (int)(frameTimes.Count * 0.95f))];
                float worst = frameTimes[frameTimes.Count - 1];

                var l = tracking.Listener;
                var t = tracking.NetworkTracker;
                string line = $"{System.DateTime.Now:yyyy-MM-dd HH:mm} | {scene} | {people} people | {measured:0.0} s | " +
                              $"frame avg {average:0.00} ms, p95 {p95:0.00} ms, worst {worst:0.00} ms ({frameTimes.Count} frames) | " +
                              $"{packets / measured:0.0} packets/s received ({broadcaster.FramesSent} sent in total) | largest packet {l.LargestPacketBytes} B | " +
                              $"queue drops {l.DroppedMessages} | parse errors {l.ParseErrors} | handler errors {tracking.HandlerErrors} | " +
                              $"missed frames (fseq gaps) {t.MissedFrames} | late frames {t.LateOrRepeatedFrames} | people seen {minPeople}..{maxPeople} | " +
                              $"send errors {broadcaster.SendErrors}";
                Debug.Log("[KitStress] " + line);
                WriteResult(line);

                Assert.AreEqual(0, l.ParseErrors, "parse errors");
                Assert.AreEqual(0, l.DroppedMessages, "queue drops");
                Assert.AreEqual(0, tracking.HandlerErrors, "handler errors");
                Assert.AreEqual(0, t.MissedFrames, "loopback UDP must not lose packets");
                Assert.AreEqual(people, minPeople, "everybody is tracked the whole time (churn swaps people within one bundle)");
                Assert.AreEqual(people, maxPeople);
                Assert.Greater(packets / measured, FramesPerSecond * 0.8f, "packets per second");
                Assert.Greater(l.LargestPacketBytes, 60 * people, "about 60 bytes per person in one bundle");
            }
        }

        static void WriteResult(string line)
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "DeepSpaceKit-StressResults.txt");
            if (!File.Exists(file))
            {
                File.AppendAllText(file,
                    "SIMULATOR / LOOPBACK RESULTS ON A LAPTOP - NOT ON-SITE RESULTS\n" +
                    $"Unity {Application.unityVersion} | {SystemInfo.operatingSystem} | CPU {SystemInfo.processorType} ({SystemInfo.processorCount} threads) | " +
                    $"GPU {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}) | RAM {SystemInfo.systemMemorySize} MB | " +
                    $"batchmode {Application.isBatchMode}\n");
            }
            File.AppendAllText(file, line + "\n");
        }
    }
}
