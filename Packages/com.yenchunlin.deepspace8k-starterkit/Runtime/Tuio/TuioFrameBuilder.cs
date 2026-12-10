// Deep Space 8K Unity Starter Kit
// Builds TUIO 1.1 2Dcur frames the way the real Deep Space tracker sends them:
// ONE bundle per frame with "source", "alive", a "set" for EVERY person, and "fseq".
//
// Why this matters: TUIO Simulator 1.4 only sends a "set" for the cursor you are dragging, so its
// packets stay tiny. The real tracker's packet grows with the number of people
// (about 76 bytes + 60 bytes per person). Bubble Tea froze at about 8 visitors because of a
// 512-byte receive limit, and only real-tracker-style packets reveal that kind of problem.
// The kit's simulator ("Loopback UDP" mode), the stress tester and the tests all use this builder.
// (C# port of the idea in Yenchun Lin's Tools/tuio_stress_test.py, July 2026.)

using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using DeepSpaceKit.Osc;

namespace DeepSpaceKit.Tuio
{
    /// <summary>One person in a TUIO frame: session id, position 0..1 (x left -> right, y 0 = wall edge), velocity in TUIO units per second.</summary>
    public struct TuioPoint
    {
        public int Id;
        public float X, Y;          // 0..1, TUIO convention: X left -> right, Y = 0 top of the tracking area = floor edge at the wall
        public float VelocityX, VelocityY, Acceleration;

        public TuioPoint(int id, float x, float y, float vx = 0f, float vy = 0f, float accel = 0f)
        {
            Id = id; X = x; Y = y; VelocityX = vx; VelocityY = vy; Acceleration = accel;
        }
    }

    /// <summary>Builds the messages / the UDP packet of one tracker frame (source, alive, one set per person, fseq).</summary>
    public static class TuioFrameBuilder
    {
        /// <summary>The messages of one tracker frame, in the order a real tracker sends them.</summary>
        public static List<OscMessage> BuildMessages(IList<TuioPoint> points, int frameSequence, string source = "DeepSpaceKit")
        {
            var messages = new List<OscMessage>(points.Count + 3);
            if (!string.IsNullOrEmpty(source)) messages.Add(new OscMessage(TuioCursorTracker.CursorAddress, "source", source));

            var alive = new OscMessage(TuioCursorTracker.CursorAddress, "alive");
            foreach (TuioPoint p in points) alive.Values.Add(p.Id);
            messages.Add(alive);

            foreach (TuioPoint p in points)
                messages.Add(new OscMessage(TuioCursorTracker.CursorAddress, "set", p.Id, p.X, p.Y, p.VelocityX, p.VelocityY, p.Acceleration));

            messages.Add(new OscMessage(TuioCursorTracker.CursorAddress, "fseq", frameSequence));
            return messages;
        }

        /// <summary>One frame encoded as a single UDP-ready OSC bundle.</summary>
        public static byte[] BuildPacket(IList<TuioPoint> points, int frameSequence, string source = "DeepSpaceKit")
        {
            return OscCodec.EncodeBundle(BuildMessages(points, frameSequence, source));
        }
    }

    /// <summary>
    /// Sends TUIO frames over UDP (to 127.0.0.1 by default). Used by the simulator's loopback mode, the TUIO test
    /// sender and the tests. Each SendFrame() is one datagram with an increasing "fseq" frame number (starting at 1).
    /// The host name is resolved once (not every frame), and a failed send is counted instead of
    /// throwing, so a missing network cable or an unreachable computer never stops the app that is sending.
    /// </summary>
    public sealed class TuioUdpSender : System.IDisposable
    {
        readonly UdpClient client;
        readonly IPEndPoint target;
        int frame;

        /// <summary>Size of the last datagram in bytes (about 76 bytes + 60 bytes per person).</summary>
        public int LastPacketBytes { get; private set; }
        /// <summary>Number of sends that failed (see LastError).</summary>
        public int SendErrors { get; private set; }
        public string LastError { get; private set; }
        /// <summary>Where the frames go.</summary>
        public IPEndPoint Target => target;

        /// <summary>Throws if <paramref name="host"/> is not an IP address and cannot be resolved.</summary>
        public TuioUdpSender(string host, int port)
        {
            target = new IPEndPoint(ResolveIPv4(host), port);
            client = new UdpClient(AddressFamily.InterNetwork);
        }

        /// <summary>Sends one frame. Returns false (and counts the error) if the operating system refused to send it.</summary>
        public bool SendFrame(IList<TuioPoint> points, string source = "DeepSpaceKit Simulator")
        {
            byte[] packet = TuioFrameBuilder.BuildPacket(points, ++frame, source);
            LastPacketBytes = packet.Length;
            try
            {
                client.Send(packet, packet.Length, target);
                return true;
            }
            catch (System.Exception e) when (e is SocketException || e is System.ObjectDisposedException)
            {
                SendErrors++;
                LastError = e.Message;
                return false;
            }
        }

        public void Dispose() => client.Close();

        static IPAddress ResolveIPv4(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return IPAddress.Loopback;
            if (IPAddress.TryParse(host.Trim(), out IPAddress ip)) return ip;
            foreach (IPAddress a in Dns.GetHostAddresses(host.Trim()))
                if (a.AddressFamily == AddressFamily.InterNetwork) return a;
            throw new SocketException((int)SocketError.HostNotFound);
        }
    }
}
