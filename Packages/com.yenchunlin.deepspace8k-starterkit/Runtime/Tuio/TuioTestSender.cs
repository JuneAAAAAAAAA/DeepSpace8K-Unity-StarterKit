// Deep Space 8K Unity Starter Kit
// Component: sends simulated walking people as real TUIO data to another app or computer.
//
// For on-site and laptop tests, replacing Yenchun Lin's Tools/tuio_stress_test.py (Bubble Tea, July 2026).
// Put it on any GameObject, set host / port / people, press Play. Typical uses:
//   * test YOUR built app on this laptop: host 127.0.0.1, port 3333, start the built .exe, press Play here;
//   * test the Deep Space computer from a laptop on the same network: host = its IP address, port 3333;
//   * stress test: 30 or 60 people, 60 frames per second.
// Each frame is ONE UDP bundle like the real tracker sends: source, alive, one "set" per person, fseq.
// Without Play mode, use the Editor window instead: menu Deep Space Kit > TUIO Test Sender.
//
// Note: if the receiving app runs on the same computer and port as a DeepSpaceTracking in THIS Unity
// (for example both on 3333), they cannot both open the port. Use a different port or the Editor window.

using UnityEngine;

namespace DeepSpaceKit.Tuio
{
    [AddComponentMenu("Deep Space Kit/TUIO Test Sender")]
    public class TuioTestSender : MonoBehaviour
    {
        [Tooltip("Computer to send to. 127.0.0.1 = this computer. Use the IP address of the Deep Space computer to test it over the network.")]
        public string host = "127.0.0.1";
        [Tooltip("UDP port the receiving app listens on. Deep Space default: 3333.")]
        public int port = 3333;
        [Tooltip("Number of simulated people on the floor.")]
        [Range(0, TuioTestBroadcaster.MaxPeople)] public int people = 30;
        [Tooltip("TUIO frames (UDP packets) per second. The real tracker sends about 30-60.")]
        [Range(1, 120)] public int framesPerSecond = 60;
        [Tooltip("Every this many seconds one person leaves and a new person (new id) enters. 0 = nobody changes.")]
        [Min(0f)] public float churnSeconds = 5f;

        TuioTestBroadcaster broadcaster;

        /// <summary>The running broadcaster (statistics: FramesSent, LargestPacketBytes, SendErrors), or null.</summary>
        public TuioTestBroadcaster Broadcaster => broadcaster;

        void OnEnable()
        {
            broadcaster = new TuioTestBroadcaster(host, port, people, framesPerSecond) { ChurnSeconds = churnSeconds };
            if (broadcaster.Start())
                Debug.Log($"[DeepSpaceKit] TUIO Test Sender: {people} people, {framesPerSecond} frames/s -> {host}:{port}");
            else
                Debug.LogWarning($"[DeepSpaceKit] TUIO Test Sender: {broadcaster.LastError}");
        }

        void OnDisable()
        {
            if (broadcaster == null) return;
            broadcaster.Stop();
            Debug.Log($"[DeepSpaceKit] TUIO Test Sender stopped after {broadcaster.FramesSent} frames " +
                      $"(largest packet {broadcaster.LargestPacketBytes} B, send errors {broadcaster.SendErrors}).");
            broadcaster = null;
        }

        void Update()
        {
            // The number of people can be changed in the Inspector while playing.
            if (broadcaster != null) broadcaster.People = people;
        }
    }
}
