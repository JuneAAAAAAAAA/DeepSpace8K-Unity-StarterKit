// Deep Space 8K Unity Starter Kit
// Built-in tracking simulator: test multi-person interaction on a normal laptop, no extra software.
//
//   Mouse (over the floor view)
//     hold left button     a person follows the mouse; release = the person leaves
//     right click          place a person who stays; right click on them again = remove
//   Keys
//     Shift + 1 ... 9      keep that many people wandering around (Shift + 0 = none)
//                          (plain number keys open the examples, see KitNavigation)
//     E                    "enter & exit" scenario: A enters, B enters, A leaves, B leaves
//     F1                   show / hide the list of all keys (drawn by KitHintBar above the hint line)
//
// Two ways of delivering the data (Inspector "Delivery"):
//   Direct        - straight into DeepSpaceTracking (default, never conflicts with a real tracker)
//   Loopback UDP  - sends real TUIO bundles to 127.0.0.1:<port>, exactly like the Deep Space tracker
//                   (one bundle per frame with a "set" for every person). Use it to test the full
//                   network path and large crowds — this is how the July 2026 "8th visitor" freeze
//                   in Bubble Tea would have shown up on a laptop.
//
// The simulated people walk in metres per second on the real 16 m x 9 m floor, so speeds and
// distances behave like real visitors. New appearances always get a new id, like a real tracker.

using System.Collections.Generic;
using DeepSpaceKit.Tuio;
using UnityEngine;

namespace DeepSpaceKit
{
    [AddComponentMenu("Deep Space Kit/Deep Space Simulator")]
    public class DeepSpaceSimulator : MonoBehaviour
    {
        public enum Delivery { Direct, LoopbackUdp }

        [Tooltip("Direct = into DeepSpaceTracking. Loopback UDP = as real TUIO packets to this computer (tests the network path).")]
        public Delivery delivery = Delivery.Direct;

        [Header("Walkers")]
        [Tooltip("Number of wandering people at start.")]
        [Range(0, 40)] public int wanderersAtStart = 0;
        [Tooltip("Walking speed range in metres per second (a calm visitor walks ~0.8-1.2 m/s).")]
        public Vector2 walkSpeed = new Vector2(0.5f, 1.4f);
        [Tooltip("How long a wanderer stays before walking off the floor, in seconds.")]
        public Vector2 stayDuration = new Vector2(12f, 40f);

        [Header("Realism")]
        [Tooltip("Random position noise in centimetres, like real camera tracking. 0 = perfectly clean data.")]
        [Range(0f, 10f)] public float jitterCentimeters = 1.5f;

        [Header("Controls")]
        public bool mouseControl = true;
        public bool keyboardControl = true;

        /// <summary>True when the simulator is allowed to run (always in the Editor; in builds only if the settings say so).</summary>
        public bool IsActive { get; private set; }
        public bool ShowHelp { get; set; }
        public int SimulatedCount => people.Count;
        /// <summary>How many walkers the simulator keeps on the floor (Shift + 0…9).</summary>
        public int Wanderers => targetWanderers;
        /// <summary>
        /// The id of the person who follows the mouse, or <see cref="NoMousePerson"/> while the left button is not held.
        /// Compare it with Participant.Id. The mouse person has no extra label (no "you"): its ring shows its number like everyone else's.
        /// In Direct mode simulated people have negative Participant ids (DeepSpaceTracking.SimulatorParticipantId),
        /// so this returns that id; in Loopback UDP mode they arrive as tracking data with the simulator's own id.
        /// Nobody holds the mouse: <see cref="NoMousePerson"/> (int.MinValue, never a real id; -1 is a simulated person now).
        /// </summary>
        public int MousePersonId => mousePerson == null ? NoMousePerson
            : delivery == Delivery.Direct ? DeepSpaceTracking.SimulatorParticipantId(mousePerson.id) : mousePerson.id;

        /// <summary>What <see cref="MousePersonId"/> returns while nobody follows the mouse.</summary>
        public const int NoMousePerson = int.MinValue;
        public string LastAction { get; private set; } = "";

        class SimPerson
        {
            public int id;
            public Vector2 position;     // floor metres (x, z)
            public Vector2 target;
            public float speed;
            public float leaveTime;      // Time.time when they start walking off
            public bool leaving;
            public bool wanderer;
            public bool pinned;
            public bool mouse;
            public Vector2 lastPosition;
        }

        readonly List<SimPerson> people = new List<SimPerson>();
        readonly List<TuioPoint> frame = new List<TuioPoint>();
        readonly List<(float time, System.Action action)> script = new List<(float, System.Action)>();
        int nextId = 1;
        int targetWanderers;
        SimPerson mousePerson;
        TuioUdpSender sender;

        void Start()
        {
            DeepSpaceSettingsData s = DeepSpace.Rig != null ? DeepSpace.Rig.Settings : new DeepSpaceSettingsData();
            IsActive = Application.isEditor || s.simulatorInBuild != 0;
            targetWanderers = wanderersAtStart;
        }

        void OnDestroy()
        {
            sender?.Dispose();
        }

        void Update()
        {
            if (!IsActive) return;

            // remember where everybody was, so Deliver() can report the velocity of this frame (also for mouse people)
            foreach (SimPerson p in people) p.lastPosition = p.position;

            if (keyboardControl) HandleKeys();
            if (mouseControl) HandleMouse();
            RunScript();
            KeepWandererCount();
            Move(Time.deltaTime);
            Deliver();
        }

        // ---------------------------------------------------------------- input

        void HandleKeys()
        {
            if (Input.GetKeyDown(KeyCode.F1)) ShowHelp = !ShowHelp;
            // Shift + 0..9 = number of walkers. (Plain number keys open the examples, see KitNavigation.)
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            for (int n = 0; n <= 9 && shift; n++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha0 + n) || Input.GetKeyDown(KeyCode.Keypad0 + n)) SetWanderers(n);
            }
            if (Input.GetKeyDown(KeyCode.E)) StartEnterExitScenario();
        }

        void HandleMouse()
        {
            bool overFloor = TryMouseFloor(out Vector2 floor);

            if (Input.GetMouseButtonDown(0) && overFloor)
            {
                // a mouse person left over from before (a missed mouse-up, or HoldMouseAt) goes first
                if (mousePerson != null) people.Remove(mousePerson);
                mousePerson = Add(floor, wanderer: false);
                mousePerson.mouse = true;
                mouseHeldByScript = false;
            }
            if (mousePerson != null)
            {
                if (overFloor) mousePerson.position = floor;
                // "button not held" instead of "button released in this frame": Unity can miss the release
                // (released outside the Game view, focus change), which used to leave a ghost person on the floor forever.
                if (!Input.GetMouseButton(0) && !mouseHeldByScript)
                {
                    people.Remove(mousePerson);
                    mousePerson = null;
                }
            }

            if (Input.GetMouseButtonDown(1) && overFloor)
            {
                SimPerson hit = null;
                foreach (SimPerson p in people)
                    if (p.pinned && Vector2.Distance(p.position, floor) < 0.5f) { hit = p; break; }

                if (hit != null) people.Remove(hit);
                else Add(floor, wanderer: false).pinned = true;
            }
        }

        /// <summary>Mouse position on the floor in metres, if the mouse is over the floor view.</summary>
        public bool TryMouseFloor(out Vector2 floor)
        {
            floor = default;
            DeepSpaceRig rig = DeepSpace.Rig;
            if (rig == null) return false;

            // In a built app with several displays, ask which display the mouse is on.
            Vector3 relative = Display.RelativeMouseAt(Input.mousePosition);
            if (relative != Vector3.zero && Display.displays.Length > 1)
                return rig.TryScreenToFloor(new Vector3(relative.x, relative.y), (int)relative.z, out floor);

            // Editor / single display: the Game view the mouse is in.
            return rig.TryScreenToFloor(Input.mousePosition, rig.FloorCamera != null ? rig.FloorCamera.targetDisplay : 0, out floor);
        }

        // ---------------------------------------------------------------- public controls (also used by tests and the menu)

        /// <summary>
        /// The same as holding the left mouse button on this floor point (metres, x = right, y = towards
        /// the wall): the mouse person appears there, or moves there. For tests and scripted demos.
        /// </summary>
        public void HoldMouseAt(Vector2 floor)
        {
            if (mousePerson == null)
            {
                mousePerson = Add(floor, wanderer: false);
                mousePerson.mouse = true;
                mouseHeldByScript = true; // stays until ClearAll or a real click, even though no mouse button is held
            }
            mousePerson.position = floor;
        }

        bool mouseHeldByScript; // true while the mouse person comes from HoldMouseAt, not from the real mouse

        /// <summary>Keep exactly <paramref name="count"/> wandering people on the floor.</summary>
        public void SetWanderers(int count)
        {
            targetWanderers = Mathf.Clamp(count, 0, 60);
            LastAction = $"{targetWanderers} wandering";
        }

        /// <summary>Everybody leaves at once (tests and scripts; no key).</summary>
        public void ClearAll()
        {
            people.Clear();
            script.Clear();
            mousePerson = null;
            targetWanderers = 0;
            LastAction = "cleared";
        }

        /// <summary>
        /// Shows what happens when a 2nd person enters and the 1st leaves.
        /// A enters on the left (t = 0 s), B enters on the right (3 s), A leaves (6 s), B leaves (9 s).
        /// </summary>
        public void StartEnterExitScenario()
        {
            ClearAll();
            LastAction = "scenario: enter & exit";
            DeepSpaceMapping m = DeepSpace.Mapping;
            SimPerson a = null, b = null;
            float t = Time.time;
            script.Add((t + 0.0f, () => { a = Add(new Vector2(-m.floorWidth * 0.3f, 0f), false); a.target = new Vector2(-1.5f, 1f); a.speed = 0.9f; LastAction = "A enters"; }));
            script.Add((t + 3.0f, () => { b = Add(new Vector2(m.floorWidth * 0.3f, -1f), false); b.target = new Vector2(1.5f, 0.5f); b.speed = 0.9f; LastAction = "B enters"; }));
            script.Add((t + 6.0f, () => { people.Remove(a); LastAction = "A leaves"; }));
            script.Add((t + 9.0f, () => { people.Remove(b); LastAction = "B leaves — scenario done"; }));
        }

        /// <summary>Puts <paramref name="count"/> wandering people on the floor at once (stress test for tests and scripts; no key).</summary>
        public void StartCrowdTest(int count)
        {
            ClearAll();
            DeepSpaceMapping m = DeepSpace.Mapping;
            for (int i = 0; i < count; i++)
            {
                var p = Add(RandomPointOnFloor(m, 0.5f), true);
                p.target = RandomPointOnFloor(m, 0.5f);
            }
            targetWanderers = count;
            LastAction = $"crowd test: {count} people";
        }

        /// <summary>Adds one simulated person at a floor position (metres). Returns it so scripts can steer it.</summary>
        SimPerson Add(Vector2 floor, bool wanderer)
        {
            var p = new SimPerson
            {
                id = nextId++,
                position = floor,
                lastPosition = floor,
                target = floor,
                wanderer = wanderer,
                speed = Random.Range(walkSpeed.x, walkSpeed.y),
                leaveTime = Time.time + Random.Range(stayDuration.x, stayDuration.y),
            };
            people.Add(p);
            return p;
        }

        // ---------------------------------------------------------------- simulation

        /// <summary>
        /// Runs the scenario steps whose time has come, in the order they were added (oldest first).
        /// Oldest first matters: newest-first, after a long frame (several steps due at
        /// once) "A leaves" could run before "A enters" and person A would never leave.
        /// </summary>
        void RunScript()
        {
            while (script.Count > 0 && Time.time >= script[0].time)
            {
                System.Action action = script[0].action;
                script.RemoveAt(0);
                action();
            }
        }

        void KeepWandererCount()
        {
            int wanderers = 0;
            foreach (SimPerson p in people) if (p.wanderer && !p.leaving) wanderers++;

            DeepSpaceMapping m = DeepSpace.Mapping;
            while (wanderers < targetWanderers)
            {
                // enter from a random edge, walk to a random point
                Vector2 edge = RandomPointOnEdge(m);
                SimPerson p = Add(edge, true);
                p.target = RandomPointOnFloor(m, 1f);
                wanderers++;
            }
            for (int i = people.Count - 1; i >= 0 && wanderers > targetWanderers; i--)
            {
                if (people[i].wanderer && !people[i].leaving)
                {
                    StartLeaving(people[i], m);
                    wanderers--;
                }
            }
        }

        void Move(float dt)
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            for (int i = people.Count - 1; i >= 0; i--)
            {
                SimPerson p = people[i];
                if (p.mouse || p.pinned) continue;

                Vector2 toTarget = p.target - p.position;
                float step = p.speed * dt;
                if (toTarget.magnitude <= step)
                {
                    p.position = p.target;
                    if (p.leaving)
                    {
                        people.RemoveAt(i); // walked off the floor
                        continue;
                    }
                    if (p.wanderer) p.target = RandomPointOnFloor(m, 0.6f);
                }
                else
                {
                    p.position += toTarget / toTarget.magnitude * step;
                }

                if (p.wanderer && !p.leaving && Time.time > p.leaveTime) StartLeaving(p, m);
            }
        }

        void StartLeaving(SimPerson p, DeepSpaceMapping m)
        {
            p.leaving = true;
            // walk to the nearest side edge, then a little past it
            float hw = m.floorWidth * 0.5f, hd = m.floorDepth * 0.5f;
            float dLeft = p.position.x + hw, dRight = hw - p.position.x, dFar = p.position.y + hd;
            if (dFar < dLeft && dFar < dRight) p.target = new Vector2(p.position.x, -hd - 0.3f);
            else p.target = new Vector2(dLeft < dRight ? -hw - 0.3f : hw + 0.3f, p.position.y);
        }

        void Deliver()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            frame.Clear();
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            foreach (SimPerson p in people)
            {
                Vector2 noisy = p.position;
                if (jitterCentimeters > 0f) noisy += Random.insideUnitCircle * (jitterCentimeters * 0.01f);
                if (!m.IsOnFloor(noisy) && p.leaving) continue; // off the floor = no longer tracked

                // Convert metres back to raw tracking values (inverse calibration), so the data takes
                // exactly the same path through DeepSpaceTracking as real tracker data.
                Vector2 tuio = m.FloorToTracking(noisy);
                Vector2 tuioPrev = m.FloorToTracking(p.lastPosition);
                Vector2 vel = (tuio - tuioPrev) / dt;
                frame.Add(new TuioPoint(p.id, tuio.x, tuio.y, vel.x, vel.y, 0f));
            }

            if (delivery == Delivery.Direct)
            {
                sender?.Dispose();
                sender = null;
                if (DeepSpace.Tracking != null) DeepSpace.Tracking.SubmitSimulatorFrame(frame);
            }
            else
            {
                if (DeepSpace.Tracking != null) DeepSpace.Tracking.ClearSimulator();
                // send to the port the tracking component actually listens on, and follow port
                // changes at runtime (the sender used to keep the first port forever).
                int port = DeepSpace.Tracking != null && DeepSpace.Tracking.ListeningPort > 0 ? DeepSpace.Tracking.ListeningPort
                         : DeepSpace.Rig != null ? DeepSpace.Rig.Settings.tuioPort : 3333;
                if (sender != null && sender.Target.Port != port)
                {
                    sender.Dispose();
                    sender = null;
                }
                if (sender == null) sender = new TuioUdpSender("127.0.0.1", port);
                sender.SendFrame(frame);
            }
        }

        /// <summary>Size of the last loopback packet in bytes (0 in Direct mode). Shows how the bundle grows per person.</summary>
        public int LastPacketBytes => sender != null ? sender.LastPacketBytes : 0;

        static Vector2 RandomPointOnFloor(DeepSpaceMapping m, float margin)
        {
            return new Vector2(Random.Range(-m.floorWidth * 0.5f + margin, m.floorWidth * 0.5f - margin),
                               Random.Range(-m.floorDepth * 0.5f + margin, m.floorDepth * 0.5f - margin));
        }

        static Vector2 RandomPointOnEdge(DeepSpaceMapping m)
        {
            float hw = m.floorWidth * 0.5f - 0.05f, hd = m.floorDepth * 0.5f - 0.05f;
            switch (Random.Range(0, 3)) // left, right or far edge (people do not walk out of the wall)
            {
                case 0: return new Vector2(-hw, Random.Range(-hd, hd));
                case 1: return new Vector2(hw, Random.Range(-hd, hd));
                default: return new Vector2(Random.Range(-hw, hw), -hd);
            }
        }
    }
}
