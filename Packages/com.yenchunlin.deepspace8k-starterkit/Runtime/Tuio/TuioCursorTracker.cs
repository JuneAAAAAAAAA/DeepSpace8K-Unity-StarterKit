// Deep Space 8K Unity Starter Kit
// TUIO 1.1 "/tuio/2Dcur" cursor tracker: keeps a list of cursors (= tracked people) from TUIO messages.
//
// SOURCE: this is Yenchun Lin's Bubble Tea version of Tiago Martins' TuioCursorManager:
//   Bubble Tea - V2/Assets/Scripts/Deep Space/TuioCursorManager.cs
// The method names, the order of operations and most comments are kept on purpose, so you can
// compare this file side by side with the original. What the kit changed, and why:
//   * It is a plain C# class instead of a MonoBehaviour that inherits OSCReceiver. Receiving UDP
//     (OscUdpListener) and understanding TUIO (this class) are now separate, so this logic can be
//     unit-tested and the simulator can feed it directly. DeepSpaceTracking connects the two.
//   * The calls into Bubble Tea's own artwork code were left out: they belong to the artwork, not to tracking.
//   * Time is passed in as a parameter (`now`) instead of reading Time.unscaledTime, for testing.
//   * TUIO velocity and acceleration are stored too (every TUIO 1.1 cursor message carries them).
//   * UnityEvents became C# events (Added / Updated / Removed) because this is no longer a component.
//
// How TUIO describes people (one bundle per tracker frame):
//   /tuio/2Dcur source <name>                       (optional)
//   /tuio/2Dcur alive  <id> <id> <id> ...           every id that is still present
//   /tuio/2Dcur set    <id> <x> <y> <vx> <vy> <a>   one per person: position 0..1, velocity, acceleration
//   /tuio/2Dcur fseq   <frame number>
// Coordinates: x 0..1 = left -> right, y 0..1 = top -> bottom of the tracking area
// (in the Deep Space kit setup: y = 0 is the floor edge at the wall).

using System;
using System.Collections.Generic;
using DeepSpaceKit.Osc;
using UnityEngine;

namespace DeepSpaceKit.Tuio
{
    /// <summary>
    /// Represents the cursor information received from TUIO, and an "alive" flag to help remove old cursors.
    /// [Tiago Martins · 2023] class and fields x, y, id, alive.
    /// [Bubble Tea · Yenchun Lin · 2026-07] lastSeenTime, for the stale-cursor safety net.
    /// velocity and acceleration (from the TUIO message) and firstSeenTime.
    /// </summary>
    public sealed class Tuio2DCursorInfo
    {
        /// <summary>TUIO session id. Unique per appearance: a person who leaves and returns gets a new id.</summary>
        public int id;
        /// <summary>Normalized position 0..1 (x: left -> right, y: top/wall edge -> bottom/far edge).</summary>
        public float x, y;
        /// <summary>Velocity as sent by the tracker, normalized units per second (0 if the tracker does not send it).</summary>
        public float velocityX, velocityY;
        /// <summary>Motion acceleration as sent by the tracker (0 if not sent).</summary>
        public float acceleration;
        /// <summary>Set to false at every "alive" message and back to true if the id is listed. Not-alive cursors are removed.</summary>
        public bool alive;
        /// <summary>Time (seconds) when any TUIO message last mentioned this cursor.</summary>
        public double lastSeenTime;
        /// <summary>Time (seconds) when this cursor was added.</summary>
        public double firstSeenTime;
    }

    public sealed class TuioCursorTracker
    {
        public const string CursorAddress = "/tuio/2Dcur";

        // [Tiago Martins · 2023] "When true, will wait for a valid position before invoking onCursorAdded (which is generally preferable)."
        public bool waitForCursorPosition = true;

        // [Bubble Tea · Yenchun Lin · 2026-07] from Assets/Scripts/Deep Space/TuioCursorManager.cs — "Remove cursors that have not been referenced
        // by any TUIO message for this many seconds. Protects against trackers that drop remove events. Set to 0 to disable."
        public float staleCursorTimeout = 3f;

        // Events which allow other scripts to know when cursors are added, updated or removed.
        public event Action<Tuio2DCursorInfo> Added;
        public event Action<Tuio2DCursorInfo> Updated;
        public event Action<Tuio2DCursorInfo> Removed;

        // Dictionary of cursors, indexed by cursor id (as per TUIO)
        readonly Dictionary<int, Tuio2DCursorInfo> cursors = new Dictionary<int, Tuio2DCursorInfo>();

        // This list will be used to index cursors that are not alive and should be removed
        readonly List<Tuio2DCursorInfo> deadCursors = new List<Tuio2DCursorInfo>();

        /// <summary>Number of currently tracked TUIO cursors (diagnostics). [Bubble Tea · Yenchun Lin · 2026-07]</summary>
        public int ActiveCursorCount => cursors.Count;

        /// <summary>Time of the last successful cursor add/update, or -1 (diagnostics). [Bubble Tea · Yenchun Lin · 2026-07]</summary>
        public double LastCursorUpdateTime { get; private set; } = -1;

        /// <summary>All current cursors (read only).</summary>
        public IEnumerable<Tuio2DCursorInfo> Cursors => cursors.Values;

        /// <summary>Last "fseq" frame number, or -1 (for diagnostics).</summary>
        public int LastFrame { get; private set; } = -1;
        /// <summary>Messages that were 2Dcur but could not be used (wrong types, too short). </summary>
        public int MalformedMessages { get; private set; }
        /// <summary>Name sent in the optional "source" message. </summary>
        public string LastSource { get; private set; }
        /// <summary>
        /// Frames that never arrived, judging by jumps in "fseq" (e.g. fseq 10 then 13 = 2 missing).
        /// A growing number means UDP packets are lost between the tracker and this computer.
        /// </summary>
        public int MissedFrames { get; private set; }
        /// <summary>Frames that arrived late or twice (fseq not newer than the last one). Counted only; their data is still applied. </summary>
        public int LateOrRepeatedFrames { get; private set; }
        /// <summary>Times the frame number jumped far back, which usually means the tracker was restarted. </summary>
        public int FrameSequenceResets { get; private set; }

        /// <summary>A jump back by more than this many frames is treated as a tracker restart, not as a late packet.</summary>
        const int FrameResetThreshold = 100;

        public bool TryGet(int id, out Tuio2DCursorInfo cursor) => cursors.TryGetValue(id, out cursor);

        /// <summary>
        /// Handles one OSC message (other addresses are ignored). Call for every message, in the order received.
        /// <paramref name="now"/> is the current time in seconds (DeepSpaceTracking passes Time.unscaledTimeAsDouble).
        /// Returns true if it was a /tuio/2Dcur message.
        /// </summary>
        public bool Process(OscMessage oscMessage, double now)
        {
            if (oscMessage == null || oscMessage.Address != CursorAddress) return false;
            lastMessageTime = now;
            HandleTuio2DCursor(oscMessage, now);
            return true;
        }

        void HandleTuio2DCursor(OscMessage oscMessage, double now)
        {
            // Handle TUIO cursor messages differently, depending on their content:
            //  "alive" messages are a list of ids for cursors that are still present;
            //  "set" messages are the current position and other data for a single cursor.

            // [Bubble Tea · Yenchun Lin · 2026-07] Defensive: real trackers can send unexpected or partial messages
            // ("fseq", "source", empty bundles...); none of these may throw, or the whole frame's
            // message dispatch would be aborted.
            if (oscMessage.Values.Count == 0) return;

            string command = oscMessage.GetString(0);

            if (command == "alive")
            {
                HandleTuioCursorsAlive(oscMessage, now);
            }
            else if (command == "set")
            {
                HandleTuioCursorSet(oscMessage, now);
            }
            else if (command == "fseq") // keep the frame number for the HUD and count gaps
            {
                if (oscMessage.TryGetInt(1, out int frame)) CountFrame(frame);
            }
            else if (command == "source")
            {
                LastSource = oscMessage.GetString(1);
            }
        }

        // [Tiago Martins · 2023] from TuioCursorManager.cs HandleTuioCursorsAlive() — the loops and comments are his;
        // the kit adds the malformed-id guard (Yenchun Lin), lastSeenTime and the start position in the middle.
        void HandleTuioCursorsAlive(OscMessage oscMessage, double now)
        {
            // Reset the "alive" state of all known cursors.
            // This state will then be updated below, based on TUIO data.
            foreach (Tuio2DCursorInfo cursor in cursors.Values)
            {
                cursor.alive = false;
            }

            // TUIO "alive" messages are a list of ids for cursors that are still present.
            // We go through this list of ids one by one.
            for (int i = 1; i < oscMessage.Values.Count; i++)
            {
                // [Bubble Tea · Yenchun Lin · 2026-07] Get a cursor id from the message. Skip malformed entries instead of throwing.
                if (!oscMessage.TryGetInt(i, out int cursorId))
                {
                    MalformedMessages++;
                    continue;
                }

                // If the cursor is known (i.e. is indexed in the cursors Dictionary),
                // we mark that cursor as being "alive".
                if (cursors.TryGetValue(cursorId, out Tuio2DCursorInfo cursor))
                {
                    cursor.alive = true;
                    cursor.lastSeenTime = now;
                }
                // Otherwise we have a new cursor, but we don't know its exact position yet.
                // If we chose not to wait for a valid position, we can now create a new cursor,
                // add it to our Dictionary and invoke the respective event.
                else if (!waitForCursorPosition)
                {
                    // start in the middle (0.5, 0.5) instead of the corner (0, 0).
                    Tuio2DCursorInfo newCursor = new Tuio2DCursorInfo
                    {
                        id = cursorId, x = 0.5f, y = 0.5f, alive = true, lastSeenTime = now, firstSeenTime = now,
                    };
                    cursors[cursorId] = newCursor;
                    LastCursorUpdateTime = now;
                    Added?.Invoke(newCursor);
                }
            }

            // Now that we know which cursors are "alive", we can remove the other ones.
            RemoveDeadCursors();
        }

        // [Tiago Martins · 2023] from TuioCursorManager.cs HandleTuioCursorSet() — the structure and comments are his;
        // the kit adds the length / number checks (Yenchun Lin), lastSeenTime and the TUIO velocity and acceleration.
        void HandleTuioCursorSet(OscMessage oscMessage, double now)
        {
            // TUIO "set" messages are the current position and other data for a single cursor.
            // [Bubble Tea · Yenchun Lin · 2026-07] A valid 2Dcur "set" has at least: "set", id, x, y. Ignore partial/malformed ones.
            // TryGetFloat tolerates ints where floats are expected and rejects NaN / Infinity
            // (Yenchun Lin's version checked float.IsNaN / IsInfinity here directly).
            if (oscMessage.Values.Count < 4 ||
                !oscMessage.TryGetInt(1, out int cursorId) ||
                !oscMessage.TryGetFloat(2, out float x) ||
                !oscMessage.TryGetFloat(3, out float y))
            {
                MalformedMessages++;
                return;
            }

            // If the cursor is known (i.e. indexed in the cursors Dictionary),
            // we mark it as being "alive", update its state (position) based on the message and invoke the respective event.
            if (cursors.TryGetValue(cursorId, out Tuio2DCursorInfo cursor))
            {
                cursor.alive = true;
                cursor.lastSeenTime = now;
                ReadPositionAndMotion(cursor, oscMessage, x, y);
                LastCursorUpdateTime = now;
                Updated?.Invoke(cursor);
            }
            // Otherwise we have a new cursor.
            // This cursor may have already shown up in the "alive" message, without an actual position.
            // If we chose to wait for a valid position, we can now create a new cursor, fill in the cursor data,
            // add it to our Dictionary and invoke the respective event.
            else if (waitForCursorPosition)
            {
                Tuio2DCursorInfo newCursor = new Tuio2DCursorInfo
                {
                    id = cursorId, alive = true, lastSeenTime = now, firstSeenTime = now,
                };
                ReadPositionAndMotion(newCursor, oscMessage, x, y);
                cursors[cursorId] = newCursor;
                LastCursorUpdateTime = now;
                Added?.Invoke(newCursor);
            }
        }

        /// <summary>
        /// Diagnostics for the "fseq" frame number (the last message of every tracker bundle).
        /// Why only counting, not dropping late frames like the TUIO reference client: this tracker applies every
        /// message as it arrives (Yenchun Lin's design, no per-bundle buffering), and on the Deep Space network packets
        /// practically never arrive out of order. Dropping "old" frames would also freeze tracking after a tracker
        /// restart (fseq starts again at a low number). fseq -1 means "no frame number" in TUIO and is ignored.
        /// </summary>
        void CountFrame(int frame)
        {
            if (frame < 0) return;
            if (LastFrame >= 0)
            {
                if (frame > LastFrame) MissedFrames += frame - LastFrame - 1;
                else if (LastFrame - frame > FrameResetThreshold) FrameSequenceResets++;
                else
                {
                    LateOrRepeatedFrames++;
                    return; // keep the newest frame number
                }
            }
            LastFrame = frame;
        }

        // TUIO 2Dcur "set": id, x, y, X (velocity x), Y (velocity y), m (motion acceleration).
        static void ReadPositionAndMotion(Tuio2DCursorInfo cursor, OscMessage oscMessage, float x, float y)
        {
            cursor.x = x;
            cursor.y = y;
            cursor.velocityX = oscMessage.GetFloat(4);
            cursor.velocityY = oscMessage.GetFloat(5);
            cursor.acceleration = oscMessage.GetFloat(6);
        }

        // [Tiago Martins · 2023] from TuioCursorManager.cs RemoveDeadCursors() — his "gather, then remove" pattern and
        // comments; the removal itself is in RemoveGatheredCursors (shared with the stale-cursor safety net).
        void RemoveDeadCursors()
        {
            // Remove all known cursors that aren't marked as being "alive".
            // If we were iterating through the Dictionary and removing at the same time, we would get an error
            // (because we are modifying a collection while going through it, and that leads to inconsistencies).
            // Instead, what we do is gather all "dead" cursors in a separate list.
            // We then go through that list (which is not being modified) and remove each cursor from the Dictionary.
            foreach (var cursor in cursors.Values)
            {
                if (!cursor.alive) deadCursors.Add(cursor);
            }
            RemoveGatheredCursors();
        }

        /// <summary>
        /// [Bubble Tea · Yenchun Lin · 2026-07] from Assets/Scripts/Deep Space/TuioCursorManager.cs RemoveStaleCursors() —
        /// Safety net for real trackers that drop remove events or stop mentioning an id in "alive" messages:
        /// any cursor that hasn't been referenced by TUIO data for staleCursorTimeout seconds is removed,
        /// so it can't accumulate forever. Call once per frame.
        /// </summary>
        public void RemoveStaleCursors(double now)
        {
            if (staleCursorTimeout <= 0f || cursors.Count == 0) return;

            foreach (var cursor in cursors.Values)
            {
                if (now - cursor.lastSeenTime > staleCursorTimeout) deadCursors.Add(cursor);
            }

            // Explain the most common reason once: the sender went completely quiet. The venue tracker sends
            // all the time, but the TUIO Simulator 1.4 used in class only sends while the mouse moves, unless its
            // "Options > Periodic Messages" is ticked, so a finger that stands still disappears after staleCursorTimeout.
            if (deadCursors.Count > 0 && !silenceHintShown && now - lastMessageTime > staleCursorTimeout)
            {
                silenceHintShown = true;
                Debug.LogWarning($"[DeepSpaceKit] {deadCursors.Count} person(s) removed: no tracking data arrived for {staleCursorTimeout:0.#} s. " +
                                 "With TUIO Simulator, tick Options > Periodic Messages there (or set \"staleTimeoutSeconds\": 0 in the settings file).");
            }
            RemoveGatheredCursors();
        }

        double lastMessageTime;   // seconds; when the last /tuio/2Dcur message arrived
        bool silenceHintShown;    // the hint above is printed only once per run

        /// <summary>Removes every cursor (raising Removed for each). used by the simulator's "clear".</summary>
        public void Clear()
        {
            deadCursors.AddRange(cursors.Values);
            RemoveGatheredCursors();
        }

        void RemoveGatheredCursors()
        {
            foreach (Tuio2DCursorInfo cursor in deadCursors)
            {
                cursors.Remove(cursor.id);

                // [Bubble Tea · Yenchun Lin · 2026-07] A throwing listener must not leave the tracker in an inconsistent
                // state (cursor removed from the Dictionary but deadCursors never cleared).
                try { Removed?.Invoke(cursor); }
                catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }

            // Clear the dead cursors list for future use.
            deadCursors.Clear();
        }
    }
}
