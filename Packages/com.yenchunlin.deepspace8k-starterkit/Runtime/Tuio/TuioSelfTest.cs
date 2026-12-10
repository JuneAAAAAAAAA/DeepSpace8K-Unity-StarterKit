// Deep Space 8K Unity Starter Kit
// The technician's self-test of the network input: key Ctrl + T (in the Unity Editor and in a built app, also in
// exhibition mode). The result is shown in the data display (which Ctrl + T opens) and written to the log.
//
// Why: on site, "the rings do not move" can have several causes: the tracker sends nothing, the network
// or the firewall blocks the data, the tracker sends to the wrong computer or port, or this app does not listen
// (wrong "tuioPort", or another program holds the port). This test checks the last part without Java, Python or a
// second computer: for 3 seconds the app sends two walking test people as real TUIO data to ITSELF (127.0.0.1, its
// own port), built by the same TuioFrameBuilder as the simulator and the TUIO Test Sender, and checks that they came
// back in through its own listener.
//   received ✓   the app and its port work. If the real tracking still does not arrive, look at the firewall, the
//                network cable / addresses, or the address and port the tracker sends to.
//   nothing      the port setting is wrong, or another program uses the port.
// The two test people really walk on the floor for those 3 seconds (for the app they are tracking data), then leave.
//
// Safe next to a real tracker: the test does not start while tracking data is arriving. (Arriving data already proves
// that the app receives, and the two data streams would remove each other's people: each "alive" list only names its
// own people.) The test people use session ids from 990001 up, far away from a tracker's usual ids.

using System;
using System.Collections.Generic;
using DeepSpaceKit.Osc;

namespace DeepSpaceKit.Tuio
{
    /// <summary>
    /// Sends <see cref="People"/> walking test people to 127.0.0.1:port for <see cref="DurationSeconds"/>
    /// and reports whether they arrived. Plain C# (no MonoBehaviour): DeepSpaceTracking drives it once per frame, the
    /// EditMode test drives it in a loop. Begin() starts it, Step() sends one frame and checks; <see cref="Line"/> is
    /// the sentence for the data display.
    /// </summary>
    public sealed class TuioSelfTest : IDisposable
    {
        /// <summary>The "source" name in the test frames: how the test recognises its own data when it comes back.</summary>
        public const string SourceName = "DeepSpaceKit Self-Test";
        /// <summary>How long the test sends, in seconds.</summary>
        public const float DurationSeconds = 3f;
        /// <summary>Extra seconds to wait for the last frames when nothing has arrived yet.</summary>
        public const float GraceSeconds = 0.5f;
        /// <summary>Number of test people.</summary>
        public const int People = 2;
        /// <summary>The test only starts if no data arrived for at least this many seconds (no real tracker is sending).</summary>
        public const float QuietSeconds = 2f;
        /// <summary>First TUIO session id of the test people.</summary>
        public const int FirstTestId = 990001;

        public enum Outcome
        {
            /// <summary>Ctrl + T was not pressed yet.</summary>
            NotRun,
            /// <summary>Sending now.</summary>
            Running,
            /// <summary>The test data came back in: the app receives on its port.</summary>
            Received,
            /// <summary>Nothing came back: wrong port, or another program has the port.</summary>
            NothingReceived,
            /// <summary>The app could not open its port at all, so there is nothing to test.</summary>
            NotListening,
            /// <summary>Not started, because tracking data is arriving already (which proves the app receives).</summary>
            RealDataArriving,
            /// <summary>The operating system refused to send to 127.0.0.1 (very rare).</summary>
            CannotSend,
        }

        public Outcome Result { get; private set; } = Outcome.NotRun;
        public bool IsRunning => Result == Outcome.Running;
        /// <summary>True for the two results that mean "the app receives": shown in green.</summary>
        public bool IsGoodNews => Result == Outcome.Received || Result == Outcome.RealDataArriving;
        /// <summary>The port that was tested.</summary>
        public int Port { get; private set; }
        /// <summary>Test frames sent in the last run.</summary>
        public int FramesSent { get; private set; }
        /// <summary>The result in one sentence for the data display ("" before the first Ctrl + T).</summary>
        public string Line => Describe(Result, Port, sendError);

        TuioUdpSender sender;
        TuioTestCrowd crowd;
        readonly List<TuioPoint> points = new List<TuioPoint>(People);
        float elapsed;          // seconds since Begin
        int packetsAtStart;     // the listener's packet counter when the test began
        bool arrived;           // a test frame came back in
        string sendError = "";

        /// <summary>
        /// Starts a test of <paramref name="listener"/> (the app's open port, or null if it could not be opened) on
        /// <paramref name="port"/>. Ends at once (with a result) if there is no listener or if data is arriving already.
        /// </summary>
        public void Begin(OscUdpListener listener, int port)
        {
            Stop();
            Port = port;
            elapsed = 0f;
            arrived = false;
            FramesSent = 0;
            sendError = "";

            if (listener == null || !listener.IsRunning) { Result = Outcome.NotListening; return; }
            float silent = listener.SecondsSinceLastPacket; // negative = nothing ever arrived
            if (silent >= 0f && silent < QuietSeconds) { Result = Outcome.RealDataArriving; return; }

            try { sender = new TuioUdpSender("127.0.0.1", port); }
            catch (Exception e)
            {
                sendError = e.Message;
                Result = Outcome.CannotSend;
                return;
            }
            crowd = new TuioTestCrowd(People, seed: 7, firstId: FirstTestId) { ChurnSeconds = 0f };
            packetsAtStart = listener.PacketsReceived;
            Result = Outcome.Running;
        }

        /// <summary>
        /// Call once per frame while <see cref="IsRunning"/>, AFTER the listener's messages of this frame were given to
        /// <paramref name="tracker"/>. Sends the next test frame (<paramref name="dt"/> = seconds since the last call) and
        /// looks whether test data came back. Returns true in the frame in which the test ends (then read <see cref="Line"/>).
        /// </summary>
        public bool Step(float dt, OscUdpListener listener, TuioCursorTracker tracker)
        {
            if (!IsRunning) return false;
            if (listener != null && listener.PacketsReceived > packetsAtStart && tracker != null && tracker.LastSource == SourceName)
                arrived = true;

            elapsed += dt;
            if (elapsed < DurationSeconds)
            {
                crowd.Step(dt);
                crowd.FillPoints(points);
                if (sender.SendFrame(points, SourceName)) FramesSent++;
                else sendError = sender.LastError ?? "";
                return false;
            }
            if (!arrived && elapsed < DurationSeconds + GraceSeconds) return false; // the last frames may still be on their way

            // one empty frame: "nobody is alive any more", so the two test people leave the floor at once
            points.Clear();
            sender.SendFrame(points, SourceName);
            Result = arrived ? Outcome.Received : FramesSent == 0 && sendError.Length > 0 ? Outcome.CannotSend : Outcome.NothingReceived;
            Stop();
            return true;
        }

        /// <summary>The sentence for each result. <paramref name="port"/> is the tested port.</summary>
        public static string Describe(Outcome result, int port, string error = "")
        {
            switch (result)
            {
                case Outcome.Running:
                    return $"Self-test: sending {People} test people to this app (127.0.0.1, port {port}) for {DurationSeconds:0} s …";
                case Outcome.Received:
                    return "Self-test: received ✓ — the app works; if real tracking still does not arrive, check firewall / network / tracker address";
                case Outcome.NothingReceived:
                    return $"Self-test: nothing received on port {port} — check the port setting, or the port is used by another program";
                case Outcome.NotListening:
                    return $"Self-test: not possible — the app is not listening on port {port} (port in use by another program, or a wrong tuioPort)";
                case Outcome.RealDataArriving:
                    return "Self-test: not started — tracking data is arriving already, so the app receives ✓";
                case Outcome.CannotSend:
                    return $"Self-test: could not send to 127.0.0.1:{port} ({error})";
                default:
                    return "";
            }
        }

        /// <summary>Stops sending. A finished result is kept; a test stopped half-way counts as not run.</summary>
        public void Stop()
        {
            if (Result == Outcome.Running) Result = Outcome.NotRun;
            sender?.Dispose();
            sender = null;
            crowd = null;
        }

        public void Dispose() => Stop();
    }
}
