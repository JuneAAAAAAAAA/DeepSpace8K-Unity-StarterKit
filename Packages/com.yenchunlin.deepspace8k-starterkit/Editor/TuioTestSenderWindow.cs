// Deep Space 8K Unity Starter Kit — Editor
// Window: Deep Space Kit > TUIO Test Sender. Sends simulated walking people as real TUIO data, also when
// Unity is NOT in Play mode (so you can test a built app, or the Deep Space computer over the network,
// from the Editor). Each frame is one UDP bundle like the real tracker: source, alive, one "set" per person, fseq.
//
// Command line (batchmode stress test, no window):
//   Unity.exe -batchmode -quit -projectPath <kit> -executeMethod DeepSpaceKit.EditorTools.TuioTestSenderWindow.SendFromCommandLine
//             -tuioPeople 30 -tuioSeconds 20 [-tuioHost 127.0.0.1] [-tuioPort 3333] [-tuioFps 60] [-tuioChurn 5]
//
// replaces Yenchun Lin's Tools/tuio_stress_test.py (Bubble Tea, July 2026) for students without Python.

using System;
using System.Threading;
using DeepSpaceKit.Tuio;
using UnityEditor;
using UnityEngine;

namespace DeepSpaceKit.EditorTools
{
    public class TuioTestSenderWindow : EditorWindow
    {
        // Settings are remembered between Editor sessions (EditorPrefs).
        string host = "127.0.0.1";
        int port = 3333;
        int people = 30;
        int framesPerSecond = 60;
        float churnSeconds = 5f;

        TuioTestBroadcaster broadcaster;

        [MenuItem("Deep Space Kit/TUIO Test Sender", priority = 40)]
        static void Open() => GetWindow<TuioTestSenderWindow>("TUIO Test Sender");

        void OnEnable()
        {
            host = EditorPrefs.GetString("DeepSpaceKit.TuioTest.host", host);
            port = EditorPrefs.GetInt("DeepSpaceKit.TuioTest.port", port);
            people = EditorPrefs.GetInt("DeepSpaceKit.TuioTest.people", people);
            framesPerSecond = EditorPrefs.GetInt("DeepSpaceKit.TuioTest.fps", framesPerSecond);
            churnSeconds = EditorPrefs.GetFloat("DeepSpaceKit.TuioTest.churn", churnSeconds);
        }

        void OnDisable()
        {
            StopSending(); // closing the window (or a script reload) stops the sender thread
            EditorPrefs.SetString("DeepSpaceKit.TuioTest.host", host);
            EditorPrefs.SetInt("DeepSpaceKit.TuioTest.port", port);
            EditorPrefs.SetInt("DeepSpaceKit.TuioTest.people", people);
            EditorPrefs.SetInt("DeepSpaceKit.TuioTest.fps", framesPerSecond);
            EditorPrefs.SetFloat("DeepSpaceKit.TuioTest.churn", churnSeconds);
        }

        void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Sends simulated people as real TUIO 1.1 /tuio/2Dcur bundles (one \"set\" per person, like the Deep Space tracker).\n" +
                "Same computer: host 127.0.0.1. Another computer: its IP address. The receiver must listen on the port " +
                "(a Unity scene in Play mode or a built app). Simulator / test data only, not a replacement for an on-site test.",
                MessageType.Info);

            bool running = broadcaster != null && broadcaster.IsRunning;
            using (new EditorGUI.DisabledScope(running))
            {
                host = EditorGUILayout.TextField("Host", host);
                port = Mathf.Clamp(EditorGUILayout.IntField("Port", port), 1, 65535);
                framesPerSecond = EditorGUILayout.IntSlider("Frames per second", framesPerSecond, 1, 120);
                churnSeconds = Mathf.Max(0f, EditorGUILayout.FloatField(new GUIContent("Churn (s)", "Every this many seconds one person leaves and a new one enters. 0 = off."), churnSeconds));
            }
            people = EditorGUILayout.IntSlider("People", people, 0, TuioTestBroadcaster.MaxPeople);
            if (running) broadcaster.People = people;

            EditorGUILayout.Space();
            if (!running)
            {
                if (GUILayout.Button("Start sending", GUILayout.Height(28))) StartSending();
            }
            else if (GUILayout.Button("Stop", GUILayout.Height(28))) StopSending();

            if (broadcaster != null)
            {
                EditorGUILayout.LabelField("Frames sent", $"{broadcaster.FramesSent}  ({broadcaster.FramesSent / Math.Max(0.001, broadcaster.SecondsRunning):0} per second)");
                EditorGUILayout.LabelField("Packet size", $"{broadcaster.LastPacketBytes} B (largest {broadcaster.LargestPacketBytes} B)");
                if (broadcaster.SendErrors > 0) EditorGUILayout.HelpBox($"{broadcaster.SendErrors} send errors. Last: {broadcaster.LastError}", MessageType.Warning);
            }
        }

        void Update()
        {
            if (broadcaster != null && broadcaster.IsRunning) Repaint(); // live statistics
        }

        void StartSending()
        {
            StopSending();
            broadcaster = new TuioTestBroadcaster(host, port, people, framesPerSecond) { ChurnSeconds = churnSeconds };
            if (!broadcaster.Start()) Debug.LogWarning("[DeepSpaceKit] " + broadcaster.LastError);
        }

        void StopSending()
        {
            broadcaster?.Stop();
        }

        // ---------------------------------------------------------------- command line

        /// <summary>
        /// Batchmode entry point: sends for -tuioSeconds seconds, logs the statistics, returns (use with -quit).
        /// Exit code 1 if the host cannot be resolved or every send failed.
        /// </summary>
        public static void SendFromCommandLine()
        {
            string host = Argument("-tuioHost", "127.0.0.1");
            int port = int.Parse(Argument("-tuioPort", "3333"));
            int people = int.Parse(Argument("-tuioPeople", "30"));
            int fps = int.Parse(Argument("-tuioFps", "60"));
            float seconds = float.Parse(Argument("-tuioSeconds", "20"), System.Globalization.CultureInfo.InvariantCulture);
            float churn = float.Parse(Argument("-tuioChurn", "5"), System.Globalization.CultureInfo.InvariantCulture);

            Debug.Log($"[TuioTestSender] sending {people} people at {fps} frames/s to {host}:{port} for {seconds:0.#} s (churn {churn:0.#} s)");
            using (var b = new TuioTestBroadcaster(host, port, people, fps) { ChurnSeconds = churn })
            {
                if (!b.Start())
                {
                    Debug.LogError("[TuioTestSender] " + b.LastError);
                    EditorApplication.Exit(1);
                    return;
                }
                while (b.SecondsRunning < seconds) Thread.Sleep(50);
                double elapsed = b.SecondsRunning;
                b.Stop();
                Debug.Log($"[TuioTestSender] done: {b.FramesSent} frames in {elapsed:0.0} s = {b.FramesSent / elapsed:0.0} frames/s, " +
                          $"largest packet {b.LargestPacketBytes} B, send errors {b.SendErrors}" +
                          (b.SendErrors > 0 ? $" (last: {b.LastError})" : ""));
                if (b.FramesSent == 0) EditorApplication.Exit(1);
            }
        }

        /// <summary>Value after <paramref name="name"/> on the command line, or <paramref name="fallback"/>.</summary>
        internal static string Argument(string name, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return fallback;
        }
    }
}
