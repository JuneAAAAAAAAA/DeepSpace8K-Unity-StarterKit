// Deep Space 8K Unity Starter Kit
// Simulated walking people for TUIO test sending (on-site checks and stress tests).
//
// C# replacement for Yenchun Lin's Tools/tuio_stress_test.py (Bubble Tea, July 2026), so students
// do not need Python. Like Yenchun Lin's script, it behaves like the REAL Deep Space tracker, not like TUIO Simulator:
// one bundle per frame with "source", "alive", a "set" for EVERY person and "fseq", and every few seconds one
// person leaves and a new person (with a new session id) enters, to exercise enter/exit handling.
// Yenchun Lin's script moved people in circles; here they walk between random points at real walking speeds
// (metres per second on a 16 m x 9 m floor), so the speed and heading values on the receiving side are realistic.
//
// Two classes:
//   TuioTestCrowd        - the walking people (pure maths, no Unity, no network). Deterministic for a given seed.
//   TuioTestBroadcaster  - sends a TuioTestCrowd as TUIO bundles at a fixed rate on its own background thread,
//                          so the send rate does not depend on Unity's frame rate or on Editor focus.
// Use them through the TuioTestSender component, the Editor window (Deep Space Kit > TUIO Test Sender) or the
// command line (see Editor/TuioTestSenderWindow.cs).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace DeepSpaceKit.Tuio
{
    /// <summary>
    /// A group of simulated people walking on the floor.
    /// Floor coordinates in metres: origin = floor centre, x = right (facing the wall), z = towards the wall.
    /// Output (<see cref="FillPoints"/>) is in TUIO units: x 0..1 left -> right, y 0 = wall edge .. 1 = far edge,
    /// velocity in TUIO units per second. Not thread-safe: use it from one thread only.
    /// </summary>
    public sealed class TuioTestCrowd
    {
        /// <summary>Floor size in metres (the TUIO area 0..1 covers it exactly).</summary>
        public float FloorWidthMeters = 16f, FloorDepthMeters = 9f;
        /// <summary>Walking speed range in metres per second (a calm visitor walks about 0.8-1.2 m/s).</summary>
        public float MinSpeed = 0.5f, MaxSpeed = 1.4f;
        /// <summary>Every this many seconds one person leaves and a new person (new id) enters. 0 = nobody changes.</summary>
        public float ChurnSeconds = 5f;

        /// <summary>Number of people currently on the floor.</summary>
        public int Count => walkers.Count;
        /// <summary>Total number of different session ids used so far.</summary>
        public int TotalPeople => nextId - firstId;

        sealed class Walker
        {
            public int id;
            public float x, z;               // position in metres
            public float targetX, targetZ;   // where the person is walking to, metres
            public float speed;              // metres per second
            public float vx, vz;             // current velocity, metres per second
        }

        readonly List<Walker> walkers = new List<Walker>();
        readonly Random random;
        readonly int firstId;
        int nextId;
        double churnTimer;

        /// <param name="people">How many people start on the floor.</param>
        /// <param name="seed">Random seed: the same seed gives the same walks (useful for repeatable tests).</param>
        /// <param name="firstId">First TUIO session id. Later people get firstId + 1, + 2, ... (ids are never reused).</param>
        public TuioTestCrowd(int people, int seed = 1, int firstId = 1)
        {
            random = new Random(seed);
            this.firstId = firstId;
            nextId = firstId;
            SetCount(people);
        }

        /// <summary>Adds or removes people until exactly <paramref name="people"/> are on the floor.</summary>
        public void SetCount(int people)
        {
            people = Math.Max(0, people);
            while (walkers.Count < people) walkers.Add(NewWalker());
            while (walkers.Count > people) walkers.RemoveAt(0); // the person who has been there longest leaves
        }

        /// <summary>Moves everybody forward by <paramref name="dt"/> seconds and applies the churn.</summary>
        public void Step(float dt)
        {
            if (dt <= 0f) return;

            foreach (Walker w in walkers)
            {
                float dx = w.targetX - w.x, dz = w.targetZ - w.z;
                float distance = (float)Math.Sqrt(dx * dx + dz * dz);
                float step = w.speed * dt;
                if (distance <= step || distance < 1e-6f)
                {
                    // arrived: pick a new destination, keep walking
                    w.x = w.targetX;
                    w.z = w.targetZ;
                    PickTarget(w);
                    w.vx = w.vz = 0f;
                }
                else
                {
                    w.vx = dx / distance * w.speed;
                    w.vz = dz / distance * w.speed;
                    w.x += w.vx * dt;
                    w.z += w.vz * dt;
                }
            }

            if (ChurnSeconds > 0f && walkers.Count > 0)
            {
                churnTimer += dt;
                if (churnTimer >= ChurnSeconds)
                {
                    churnTimer -= ChurnSeconds; // keep the remainder, so churn stays on schedule
                    walkers.RemoveAt(0);          // the oldest person leaves ...
                    walkers.Add(NewWalker());     // ... and someone new (new session id) enters
                }
            }
        }

        /// <summary>Writes the current people into <paramref name="points"/> (cleared first) in TUIO units.</summary>
        public void FillPoints(List<TuioPoint> points)
        {
            points.Clear();
            foreach (Walker w in walkers)
            {
                // metres -> TUIO 0..1 (same as DeepSpaceMapping.FloorToTracking without calibration)
                float u = w.x / FloorWidthMeters + 0.5f;
                float v = 0.5f - w.z / FloorDepthMeters;
                points.Add(new TuioPoint(w.id, u, v, w.vx / FloorWidthMeters, -w.vz / FloorDepthMeters, 0f));
            }
        }

        Walker NewWalker()
        {
            var w = new Walker { id = nextId++, speed = Range(MinSpeed, MaxSpeed) };
            RandomPoint(out w.x, out w.z);
            PickTarget(w);
            return w;
        }

        void PickTarget(Walker w) => RandomPoint(out w.targetX, out w.targetZ);

        void RandomPoint(out float x, out float z)
        {
            const float margin = 0.3f; // metres from the floor edge
            x = Range(-FloorWidthMeters * 0.5f + margin, FloorWidthMeters * 0.5f - margin);
            z = Range(-FloorDepthMeters * 0.5f + margin, FloorDepthMeters * 0.5f - margin);
        }

        float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
    }

    /// <summary>
    /// Sends a <see cref="TuioTestCrowd"/> as real-tracker-style TUIO bundles to host:port, at a fixed number of
    /// frames per second, on a background thread. Start() / Stop(); the statistics can be read from any thread.
    /// </summary>
    public sealed class TuioTestBroadcaster : IDisposable
    {
        /// <summary>Largest crowd the broadcaster sends: about 60 bytes per person, so 500 people is ~30 KB per UDP packet (the UDP limit is ~64 KB).</summary>
        public const int MaxPeople = 500;

        public string Host { get; }
        public int Port { get; }
        public int FramesPerSecond { get; }

        /// <summary>Wanted number of people. Can be changed while running.</summary>
        public int People
        {
            get => people;
            set => people = Math.Max(0, Math.Min(MaxPeople, value));
        }

        /// <summary>Seconds between "one person leaves, a new one enters". 0 = off. Set before Start().</summary>
        public float ChurnSeconds { get; set; } = 5f;

        public bool IsRunning => thread != null && thread.IsAlive;
        public int FramesSent => framesSent;
        public int SendErrors => sendErrors;
        public int LastPacketBytes => lastPacketBytes;
        public int LargestPacketBytes => largestPacketBytes;
        public string LastError => lastError;
        /// <summary>Seconds since Start().</summary>
        public double SecondsRunning => clock.Elapsed.TotalSeconds;

        volatile int people;
        volatile bool running;
        volatile int framesSent, sendErrors, lastPacketBytes, largestPacketBytes;
        volatile string lastError;
        readonly Stopwatch clock = new Stopwatch();
        readonly int seed;
        Thread thread;

        public TuioTestBroadcaster(string host, int port, int people, int framesPerSecond = 60, int seed = 1)
        {
            Host = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            Port = port;
            People = people;
            FramesPerSecond = Math.Max(1, Math.Min(240, framesPerSecond));
            this.seed = seed;
        }

        /// <summary>Starts sending. Returns false (see LastError) if the host name cannot be resolved.</summary>
        public bool Start()
        {
            if (IsRunning) return true;
            TuioUdpSender sender;
            try { sender = new TuioUdpSender(Host, Port); }
            catch (Exception e)
            {
                lastError = $"Cannot send to {Host}:{Port}: {e.Message}";
                return false;
            }

            running = true;
            clock.Restart();
            thread = new Thread(() => SendLoop(sender)) { IsBackground = true, Name = $"TUIO test sender {Host}:{Port}" };
            thread.Start();
            return true;
        }

        public void Stop()
        {
            running = false;
            if (thread != null && thread.IsAlive) thread.Join(500);
            thread = null;
            clock.Stop();
        }

        public void Dispose() => Stop();

        void SendLoop(TuioUdpSender sender)
        {
            var crowd = new TuioTestCrowd(people, seed) { ChurnSeconds = ChurnSeconds };
            var points = new List<TuioPoint>(MaxPeople);
            double frameSeconds = 1.0 / FramesPerSecond;
            double nextFrameTime = 0;
            var timer = Stopwatch.StartNew();

            using (sender)
            {
                while (running)
                {
                    crowd.SetCount(people);
                    crowd.Step((float)frameSeconds);
                    crowd.FillPoints(points);
                    if (sender.SendFrame(points, "DeepSpaceKit TUIO Test Sender")) framesSent++;
                    else { sendErrors++; lastError = sender.LastError; }
                    lastPacketBytes = sender.LastPacketBytes;
                    if (lastPacketBytes > largestPacketBytes) largestPacketBytes = lastPacketBytes;

                    // Wait for the next frame. Fixed schedule, so the average rate is exact even though
                    // Thread.Sleep on Windows is coarse. After a long stall, restart the schedule instead of
                    // sending a burst of catch-up frames.
                    nextFrameTime += frameSeconds;
                    double now = timer.Elapsed.TotalSeconds;
                    if (now - nextFrameTime > 0.25) nextFrameTime = now;
                    while (running && (now = timer.Elapsed.TotalSeconds) < nextFrameTime)
                    {
                        if (nextFrameTime - now > 0.002) Thread.Sleep(1);
                        else Thread.Yield();
                    }
                }
            }
        }
    }
}
