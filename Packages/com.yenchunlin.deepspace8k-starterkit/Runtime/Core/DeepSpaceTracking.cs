// Deep Space 8K Unity Starter Kit
// Turns tracking data (network TUIO and/or the simulator) into Participant objects.
//
// Use it from your own scripts:
//     foreach (Participant p in DeepSpace.Participants) { ... p.WorldPosition ... }
//     DeepSpace.Tracking.ParticipantEntered += p => Debug.Log($"Hello #{p.Number}");
//     DeepSpace.Tracking.ParticipantExited  += p => Debug.Log($"Bye #{p.Number}");
//
// Data flow:
//   OscUdpListener (background thread, UDP port 3333)  --Drain-->  networkTracker (TuioCursorTracker)
//   DeepSpaceSimulator (Direct mode)  --SubmitSimulatorFrame-->   simulatorTracker (TuioCursorTracker)
//   both trackers raise Added / Updated / Removed  -->  Participant objects (metres, smoothed)  -->  your scripts
//
// When: network data (also the simulator in Loopback UDP mode) is drained once per frame in Update, which runs
// before your scripts because of DefaultExecutionOrder(-100); every participant is smoothed there too.
// The simulator in Direct mode calls SubmitSimulatorFrame from its own Update at execution order 0 (like your
// scripts), so its enter / exit events and raw positions can arrive in the same frame before or after your Update,
// in an order Unity does not guarantee. Their smoothed values are still updated here at -100.

using System;
using System.Collections.Generic;
using DeepSpaceKit.Osc;
using DeepSpaceKit.Tuio;
using UnityEngine;
using UnityEngine.Events;

namespace DeepSpaceKit
{
    /// <summary>
    /// Keeps the list of people on the floor (<see cref="Participants"/>) up to date from TUIO data and the simulator,
    /// converts positions to metres, smooths them (frame-rate independent) and computes speed (m/s) and heading
    /// (degrees, 0 = towards the wall, 90 = to the right). One per scene (part of the Deep Space Rig prefab).
    /// </summary>
    [DefaultExecutionOrder(-100)] // update participants before any example script reads them
    [AddComponentMenu("Deep Space Kit/Deep Space Tracking")]
    public class DeepSpaceTracking : MonoBehaviour
    {
        /// <summary>
        /// The <see cref="Participant.Id"/> of a simulated person (simulator in Direct mode): minus the
        /// simulator's own id (1 → -1, 2 → -2 …). A real tracker's ids are 0 or positive, so a simulated person and a
        /// real one never have the same Id, also after the tracker has run for days (the old "+ 1,000,000" could meet a
        /// real id). Ids are keys for dictionaries only: the number people see on the floor is <see cref="Participant.Number"/>.
        /// </summary>
        public static int SimulatorParticipantId(int simulatorId) => -simulatorId;

        [Serializable] public class ParticipantEvent : UnityEvent<Participant> { }

        [Header("Network")]
        [Tooltip("Listen for TUIO data on the port from the settings file (default 3333).")]
        [SerializeField] bool listenForTuio = true;

        [Header("Behaviour (initial values come from the settings file)")]
        [Tooltip("Position smoothing in seconds. 0 = raw tracking data (jittery), 0.1 = calm, 0.5 = very floaty.")]
        [Range(0f, 1f)] public float smoothingSeconds = 0.1f;
        [Tooltip("Velocity smoothing in seconds. Higher = steadier speed values, slower to react.")]
        [Range(0f, 1f)] public float velocitySmoothingSeconds = 0.15f;
        [Tooltip("Below this speed (m/s) a person counts as standing still and their Direction is not updated.")]
        [Range(0f, 1f)] public float directionMinSpeed = 0.15f;
        [Tooltip("Seconds without data before a person is removed (lost-message safety net). 0 = off.")]
        [Min(0f)] public float staleTimeoutSeconds = 3f;
        [Tooltip("Maximum number of people handled at once. 0 = no limit.")]
        [Min(0)] public int maxParticipants = 0;
        [Tooltip("Write a status line (people, packets/s, packet size, errors, frame time) to the log every this many seconds. 0 = off. Useful in a built app: the log is in %USERPROFILE%\\AppData\\LocalLow\\<company>\\<product>\\Player.log.")]
        [Min(0f)] public float statusLogSeconds = 0f;

        [Header("Events (C# events are also available in code)")]
        public ParticipantEvent onParticipantEntered = new ParticipantEvent();
        public ParticipantEvent onParticipantExited = new ParticipantEvent();

        /// <summary>Raised once when a person enters (after their first position is known).</summary>
        public event Action<Participant> ParticipantEntered;
        /// <summary>Raised once when a person leaves. The Participant is no longer in the list and IsActive is false.</summary>
        public event Action<Participant> ParticipantExited;

        public static DeepSpaceTracking Instance { get; private set; }

        /// <summary>Everyone currently on the floor, oldest first.</summary>
        public IReadOnlyList<Participant> Participants => participants;
        public int Count => participants.Count;

        /// <summary>
        /// Open the TUIO port at start? Same as the Inspector checkbox. Set it right after AddComponent (before
        /// Start runs) to create a simulator-only tracker, e.g. in tests. Changing it later has no effect: use
        /// <see cref="OpenPort"/> / <see cref="ClosePort"/>.
        /// </summary>
        public bool ListenForTuio
        {
            get => listenForTuio;
            set => listenForTuio = value;
        }

        // Diagnostics for the HUD and for on-site checks.
        public OscUdpListener Listener => listener;
        /// <summary>The UDP port that is open (or that failed to open), 0 before Start.</summary>
        public int ListeningPort { get; private set; }
        public int TotalParticipantsSeen => numberCounter;
        public int MaxSimultaneous { get; private set; }
        /// <summary>UDP packets per second received over the last second (the real tracker sends one per frame).</summary>
        public float PacketsPerSecond { get; private set; }
        /// <summary>Number of different people ignored because <see cref="maxParticipants"/> was reached.</summary>
        public int IgnoredOverCapacity { get; private set; }
        public string Status { get; private set; } = "not started";
        public TuioCursorTracker NetworkTracker => networkTracker;
        /// <summary>
        /// The technician's self-test of the network input (key Ctrl + T): 3 s of test people sent to this
        /// app's own port. Its result sentence (<see cref="TuioSelfTest.Line"/>) is shown in the data display.
        /// </summary>
        public TuioSelfTest SelfTest { get; } = new TuioSelfTest();

        readonly List<Participant> participants = new List<Participant>(32);
        readonly Dictionary<long, Participant> byKey = new Dictionary<long, Participant>(32);
        readonly HashSet<long> ignoredKeys = new HashSet<long>();
        readonly List<OscMessage> inbox = new List<OscMessage>(256);

        TuioCursorTracker networkTracker;
        TuioCursorTracker simulatorTracker;
        OscUdpListener listener;
        DeepSpaceMapping mapping = DeepSpaceMapping.Default;
        int numberCounter;
        int lastPacketCount;
        float rateTimer;
        int simulatorFrame;
        int settingsPort = -1;   // tuioPort in the rig settings when we last looked (to follow runtime changes)

        // Reset the static instance when entering Play mode, also if "Enter Play Mode Options"
        // turns off domain reloading (then statics would survive from the previous Play session).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[DeepSpaceKit] More than one DeepSpaceTracking in the scene. Keeping the first one.", this);
                enabled = false;
                return;
            }
            Instance = this;

            networkTracker = CreateTracker(ParticipantSource.Tracking);
            simulatorTracker = CreateTracker(ParticipantSource.Simulator);
            simulatorTracker.staleCursorTimeout = 0f; // the simulator always says goodbye properly
        }

        void Start()
        {
            DeepSpaceRig rig = DeepSpaceRig.Instance;
            DeepSpaceSettingsData s = rig != null ? rig.Settings : new DeepSpaceSettingsData();
            smoothingSeconds = s.smoothingSeconds;
            staleTimeoutSeconds = s.staleTimeoutSeconds;
            maxParticipants = s.maxParticipants;
            statusLogSeconds = s.statusLogSeconds;
            settingsPort = s.tuioPort;
            if (listenForTuio) OpenPort(ValidPortOrDefault(s.tuioPort));
            else Status = "network listening is off (simulator only)";
        }

        void OnDestroy()
        {
            SelfTest.Dispose();
            ClosePort();
            if (Instance == this) Instance = null;
        }

        // OnDisable / OnEnable. Why: the Unity Editor can reload the scripts while playing ("Recompile And
        // Continue Playing"). Then OnDisable runs, every object that Unity does not save (the two trackers, the UDP listener)
        // is gone and the static Instance is null, and OnEnable runs again, but Awake and Start do not. Without these two
        // methods the tracking threw an error every frame and the old socket stayed open. (The kit also switches the
        // Editor to "Recompile After Finished Playing", see KitRecompileSetting.cs, so this is only the safety net.)
        bool reopenPortOnEnable;

        void OnDisable()
        {
            reopenPortOnEnable = listener != null || portWanted;
            SelfTest.Dispose();
            ClosePort(); // the reader thread and socket must not outlive the component
        }

        void OnEnable()
        {
            if (Instance == null) Instance = this;
            bool scriptsReloaded = networkTracker == null; // Awake always creates the trackers, so null = scripts were reloaded
            if (scriptsReloaded)
            {
                networkTracker = CreateTracker(ParticipantSource.Tracking);
                simulatorTracker = CreateTracker(ParticipantSource.Simulator);
                simulatorTracker.staleCursorTimeout = 0f;
                participants.Clear(); byKey.Clear(); ignoredKeys.Clear(); // start from an empty floor, like a new scene
                Debug.Log("[DeepSpaceKit] Scripts were reloaded while playing: tracking restarted (people on the floor are counted again).", this);
            }
            if (Instance == this && (reopenPortOnEnable || (scriptsReloaded && listenForTuio)))
                OpenPort(ListeningPort > 0 ? ListeningPort : ValidPortOrDefault(settingsPort));
        }

        /// <summary>
        /// (Re)opens the UDP port, closing the previous one. Safe to call at runtime. People from the old port stay
        /// until the stale timeout removes them. Port 0 = let the operating system pick a free port (tests).
        /// Changing "tuioPort" in the rig settings while playing calls this automatically.
        /// </summary>
        public void OpenPort(int port)
        {
            ClosePort();
            portWanted = true; // if opening fails, Update tries again every few seconds (see RetryPortIfDue)
            listener = new OscUdpListener(port);
            if (listener.Start())
            {
                if (portFailures > 0) Debug.Log($"[DeepSpaceKit] Port {listener.Port} could be opened now (after {portFailures} tries). Tracking data is received.");
                portFailures = 0;
                ListeningPort = listener.Port;
                Status = $"listening for TUIO on UDP {ListeningPort}";
                // In the Unity Editor this is the last line in the status bar after pressing Play: keep it calm and say
                // that nothing more is needed. A built app keeps the technical line (venue staff look for it in Player.log).
                if (Application.isEditor) Debug.Log($"[Deep Space Kit] Ready: the mouse simulator is active. Also listening for real tracking on port {ListeningPort}.");
                else Debug.Log($"[DeepSpaceKit] Listening for TUIO on UDP port {ListeningPort}.");
            }
            else
            {
                ListeningPort = port;
                // The data display (H) shows Status: say it in plain words there. The operating system's own
                // message ("Only one usage of each socket address ...") goes to the log, for whoever needs it.
                Status = PortProblemInWords(port, listener.PortInUse);
                // Log the first failure and then once every 30 s (the retry runs every 2 s and would flood Player.log).
                portFailures++;
                if (portFailures == 1 || Time.unscaledTime - lastPortWarningTime >= PortWarningSeconds)
                {
                    lastPortWarningTime = Time.unscaledTime;
                    Debug.LogWarning($"[DeepSpaceKit] {Status} Trying again every {PortRetrySeconds:0} s. (Details: {listener.LastError})");
                }
                listener = null;
            }
        }

        // Port retry. Why: if port 3333 is busy when the app starts (another app still closing, a second
        // Unity) or the reader dies and cannot reopen, the venue would otherwise run the whole evening without tracking.
        const float PortRetrySeconds = 2f;    // how often a failed port is tried again (seconds)
        const float PortWarningSeconds = 30f; // how often a still-failing port is written to the log (seconds)
        bool portWanted;                      // true after OpenPort, false after ClosePort: should a port be open?
        int portFailures;                     // failed tries in a row (0 = the port is open or nobody asked for one)
        float portRetryTimer;
        float lastPortWarningTime = -100f;

        /// <summary>
        /// Called every frame: while a port should be open but is not (opening failed), tries to open the
        /// same port again every <see cref="PortRetrySeconds"/> seconds. ClosePort stops the retries.
        /// </summary>
        void RetryPortIfDue()
        {
            if (!portWanted || listener != null) { portRetryTimer = 0f; return; }
            portRetryTimer += Time.unscaledDeltaTime;
            if (portRetryTimer < PortRetrySeconds) return;
            portRetryTimer = 0f;
            OpenPort(ListeningPort); // ListeningPort = the port that failed to open
        }

        /// <summary>What the data display says when the tracking port cannot be opened. <paramref name="inUse"/>: another program has it.</summary>
        public static string PortProblemInWords(int port, bool inUse) => inUse
            ? $"Port {port} is used by another program (for example another Unity or TUIO app). The simulator still works."
            : $"Port {port} could not be opened. The simulator still works.";

        /// <summary>Closes the UDP port (the simulator keeps working).</summary>
        public void ClosePort()
        {
            portWanted = false; // no more retries (OpenPort sets it again)
            listener?.Stop();
            listener = null;
            // the packet counters belong to the listener: restart the packets/s measurement
            lastPacketCount = 0;
            rateTimer = 0f;
            PacketsPerSecond = 0f;
        }

        static int ValidPortOrDefault(int port)
        {
            if (port > 0 && port <= 65535) return port;
            Debug.LogWarning($"[DeepSpaceKit] tuioPort {port} in the settings is not a valid UDP port (1-65535). Using 3333.");
            return 3333;
        }

        TuioCursorTracker CreateTracker(ParticipantSource source)
        {
            var t = new TuioCursorTracker();
            t.Added += c => OnCursorAdded(c, source);
            t.Updated += c => OnCursorUpdated(c, source);
            t.Removed += c => OnCursorRemoved(c, source);
            return t;
        }

        void Update()
        {
            DeepSpaceRig rig = DeepSpaceRig.Instance;
            if (rig != null)
            {
                mapping = rig.Mapping;
                FollowSettingsPort(rig.Settings.tuioPort);
            }
            double now = Time.unscaledTimeAsDouble;

            networkTracker.staleCursorTimeout = staleTimeoutSeconds;

            if (listener != null)
            {
                // [Bubble Tea · Yenchun Lin · 2026-07] from Assets/Scripts/OSC Utils/OSCReceiver.cs DispatchReceivedMessages() —
                // take a snapshot of the queue under the lock (Drain), then dispatch OUTSIDE the lock so slow
                // handlers never block the reader thread. Each message gets its own try/catch: previously one
                // exception skipped the queue clear, so the same bad message was replayed every frame forever
                // and tracking froze while the rest of the app kept running.
                inbox.Clear();
                listener.Drain(inbox);
                foreach (OscMessage m in inbox)
                {
                    try { networkTracker.Process(m, now); }
                    catch (Exception e)
                    {
                        handlerErrors++;
                        if (Time.unscaledTime - lastHandlerErrorWarning > 5f)
                        {
                            lastHandlerErrorWarning = Time.unscaledTime;
                            Debug.LogWarning($"[DeepSpaceKit] handler exception for [{m.Address}] ({handlerErrors} so far): {e}", this);
                        }
                    }
                }

                ReceiverWatchdog();
            }

            if (listener != null)
            {
                rateTimer += Time.unscaledDeltaTime;
                if (rateTimer >= 1f)
                {
                    PacketsPerSecond = (listener.PacketsReceived - lastPacketCount) / rateTimer;
                    lastPacketCount = listener.PacketsReceived;
                    rateTimer = 0f;
                }
            }

            RetryPortIfDue(); // a port that failed to open is tried again every 2 s
            UpdateSelfTest();
            networkTracker.RemoveStaleCursors(now);
            SmoothAll(Time.unscaledDeltaTime);
            LogStatusIfDue();
        }

        /// <summary>
        /// Ctrl + T starts the self-test (see TuioSelfTest.cs) and opens the data display, where the result
        /// appears; the result also goes to the log (Player.log in a built app). Works in every mode, also in exhibition
        /// mode, like Ctrl + H; off with "technicianKeys": 0 in a built app. While the test runs, one test frame is sent per frame, after this frame's data was read.
        /// </summary>
        void UpdateSelfTest()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (ctrl && Input.GetKeyDown(KeyCode.T) && DeepSpaceRig.TechnicianKeysActive) StartSelfTest();
            if (SelfTest.Step(Time.unscaledDeltaTime, listener, networkTracker)) Debug.Log("[DeepSpaceKit] " + SelfTest.Line);
        }

        /// <summary>Starts the self-test of the network input (what Ctrl + T does) and shows the data display.</summary>
        public void StartSelfTest()
        {
            SelfTest.Begin(listener, ListeningPort);
            Debug.Log("[DeepSpaceKit] " + SelfTest.Line);
            DeepSpaceHud hud = FindFirstObjectByType<DeepSpaceHud>();
            if (hud != null) hud.SetVisible(true, technicianKey: true);
        }

        /// <summary>Reopens the port when "tuioPort" in the rig settings is changed while playing (Inspector).</summary>
        void FollowSettingsPort(int port)
        {
            if (port == settingsPort) return;
            settingsPort = port;
            if (listenForTuio && port > 0 && port <= 65535 && port != ListeningPort) OpenPort(port);
        }

        int handlerErrors;
        float lastHandlerErrorWarning = -100f;
        float lastSilenceWarning = -100f;

        /// <summary>Exceptions thrown while handling messages (diagnostics). [Bubble Tea · Yenchun Lin · 2026-07]</summary>
        public int HandlerErrors => handlerErrors;

        /// <summary>
        /// [Bubble Tea · Yenchun Lin · 2026-07] from Assets/Scripts/OSC Utils/OSCReceiver.cs ReceiverWatchdog() —
        /// (1) restart the reader thread if it died while it should be running;
        /// (2) a throttled warning when the tracker goes silent, which answers the on-site question
        ///     "is the tracking system still sending data when the dots stop moving?".
        /// </summary>
        void ReceiverWatchdog()
        {
            if (!listener.IsRunning)
            {
                Debug.LogError("[DeepSpaceKit] UDP reader stopped unexpectedly, reopening the port.", this);
                OpenPort(ListeningPort);
                return;
            }

            float silent = listener.SecondsSinceLastPacket;
            if (silent > 1f && Time.unscaledTime - lastSilenceWarning > 5f)
            {
                lastSilenceWarning = Time.unscaledTime;
                Debug.LogWarning($"[DeepSpaceKit] no OSC packet received for {silent:0.0}s " +
                    $"(packets total: {listener.PacketsReceived}, parse errors: {listener.ParseErrors}, queue drops: {listener.DroppedMessages}).", this);
            }
        }

        // ---------------------------------------------------------------- status log

        float statusTimer;
        int statusFrames;
        float statusWorstFrame;
        bool statusFirstFrameSkipped; // the very first frame contains the scene loading time, not a real frame

        /// <summary>
        /// Every <see cref="statusLogSeconds"/> seconds, one line in the log with the numbers the HUD shows.
        /// Why: after an exhibition evening the Player.log then tells how many people were tracked and whether
        /// packets were lost, even if nobody was watching the HUD. Frame times in milliseconds (average / worst).
        /// </summary>
        void LogStatusIfDue()
        {
            if (statusLogSeconds <= 0f) return;
            if (!statusFirstFrameSkipped)
            {
                statusFirstFrameSkipped = true;
                return;
            }
            float dt = Time.unscaledDeltaTime;
            statusTimer += dt;
            statusFrames++;
            if (dt > statusWorstFrame) statusWorstFrame = dt;
            if (statusTimer < statusLogSeconds) return;

            string network = listener == null
                ? $"network: {Status}"
                : $"UDP {ListeningPort}: {PacketsPerSecond:0} packets/s, {listener.PacketsReceived} packets, last {listener.LastPacketBytes} B, " +
                  $"largest {listener.LargestPacketBytes} B, parse errors {listener.ParseErrors}, queue drops {listener.DroppedMessages}, " +
                  $"handler errors {handlerErrors}, missed frames {networkTracker.MissedFrames}, late frames {networkTracker.LateOrRepeatedFrames}";
            Debug.Log($"[DeepSpaceKit] status: {participants.Count} people (max {MaxSimultaneous}, total {numberCounter}) | {network} | " +
                      $"frame {statusTimer / statusFrames * 1000f:0.0} ms avg, {statusWorstFrame * 1000f:0.0} ms worst");
            statusTimer = 0f;
            statusFrames = 0;
            statusWorstFrame = 0f;
        }

        // ---------------------------------------------------------------- simulator entry point

        /// <summary>
        /// Feeds one simulator frame (everyone the simulator currently wants on the floor).
        /// Goes through exactly the same TUIO code path as real data, just without the network.
        /// </summary>
        public void SubmitSimulatorFrame(IList<TuioPoint> points)
        {
            double now = Time.unscaledTimeAsDouble;
            foreach (OscMessage m in TuioFrameBuilder.BuildMessages(points, ++simulatorFrame, null))
                simulatorTracker.Process(m, now);
        }

        /// <summary>Removes every simulated person.</summary>
        public void ClearSimulator() => simulatorTracker?.Clear();

        // ---------------------------------------------------------------- queries

        /// <summary>The participant with this <see cref="Participant.Id"/> (simulated people have negative ids, see <see cref="SimulatorParticipantId"/>).</summary>
        public bool TryGetParticipant(int id, out Participant participant)
        {
            foreach (Participant p in participants)
            {
                if (p.Id == id) { participant = p; return true; }
            }
            participant = null;
            return false;
        }

        /// <summary>The participant closest to a floor point (metres), or null if nobody is on the floor.</summary>
        public Participant Closest(Vector2 floorPoint, Participant exclude = null)
        {
            Participant best = null;
            float bestDistance = float.MaxValue;
            foreach (Participant p in participants)
            {
                if (p == exclude) continue;
                float d = (p.FloorPosition - floorPoint).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = p; }
            }
            return best;
        }

        /// <summary>Average floor position of everyone (metres), or the floor centre when empty.</summary>
        public Vector2 Centroid()
        {
            if (participants.Count == 0) return Vector2.zero;
            Vector2 sum = Vector2.zero;
            foreach (Participant p in participants) sum += p.FloorPosition;
            return sum / participants.Count;
        }

        // ---------------------------------------------------------------- TUIO -> Participant

        /// <summary>
        /// Internal key = source + raw TUIO id, so a tracker id can never collide with a simulator id
        /// (both start counting at small numbers; the public Participant.Id keeps them apart with the sign).
        /// </summary>
        static long Key(ParticipantSource source, int rawId) => ((long)source << 32) | (uint)rawId;

        void OnCursorAdded(Tuio2DCursorInfo c, ParticipantSource source)
        {
            long key = Key(source, c.id);

            if (byKey.ContainsKey(key))
            {
                // [Bubble Tea · Yenchun Lin · 2026-07] from Assets/Scripts/Deep Space/DeepSpaceCursorManager.cs OnCursorAdded() — "Real trackers can
                // reuse or re-announce a session id (e.g. after a missed remove). Dictionary.Add would throw on a
                // duplicate id and abort the whole message dispatch." Yenchun Lin replaced the old cursor object; the kit
                // keeps the existing Participant (same person, same colour) and treats it as an update.
                OnCursorUpdated(c, source);
                return;
            }

            if (maxParticipants > 0 && participants.Count >= maxParticipants)
            {
                if (ignoredKeys.Add(key)) IgnoredOverCapacity++;
                return;
            }
            ignoredKeys.Remove(key);

            var p = new Participant
            {
                Id = source == ParticipantSource.Simulator ? SimulatorParticipantId(c.id) : c.id, // simulator: negative
                Number = ++numberCounter,
                Source = source,
                EnterTime = Time.time,
                LastUpdateTime = Time.time,
            };
            p.Color = KitPalette.ForNumber(p.Number);
            ApplyRaw(p, c);
            p.FloorPosition = p.RawFloorPosition;
            UpdateDerived(p);

            participants.Add(p);
            byKey[key] = p;
            MaxSimultaneous = Mathf.Max(MaxSimultaneous, participants.Count);

            Raise(ParticipantEntered, onParticipantEntered, p);
        }

        void OnCursorUpdated(Tuio2DCursorInfo c, ParticipantSource source)
        {
            long key = Key(source, c.id);
            if (byKey.TryGetValue(key, out Participant p))
            {
                ApplyRaw(p, c);
                p.LastUpdateTime = Time.time;
            }
            else if (ignoredKeys.Contains(key) && (maxParticipants <= 0 || participants.Count < maxParticipants))
            {
                // someone who was ignored because the space was "full" is admitted as soon as
                // there is room again (otherwise they would stay invisible until they leave the floor).
                OnCursorAdded(c, source);
            }
        }

        void OnCursorRemoved(Tuio2DCursorInfo c, ParticipantSource source)
        {
            long key = Key(source, c.id);
            ignoredKeys.Remove(key);
            if (!byKey.TryGetValue(key, out Participant p)) return;

            byKey.Remove(key);
            participants.Remove(p);
            p.IsActive = false;
            Raise(ParticipantExited, onParticipantExited, p);
        }

        void ApplyRaw(Participant p, Tuio2DCursorInfo c)
        {
            p.TrackingPosition = new Vector2(c.x, c.y);
            p.TrackingVelocity = new Vector2(c.velocityX, c.velocityY);
            p.TrackingAcceleration = c.acceleration;
            p.RawFloorPosition = mapping.TrackingToFloor(p.TrackingPosition);
        }

        /// <summary>
        /// Exponential smoothing that does not depend on the frame rate: after <see cref="smoothingSeconds"/> the
        /// smoothed position has covered 63% of the way to the raw position, at 30 fps as at 300 fps
        /// (alpha = 1 - e^(-dt / tau)). Velocity (m/s) is the change of the smoothed position per second,
        /// smoothed the same way with <see cref="velocitySmoothingSeconds"/>; Speed is its length.
        /// </summary>
        void SmoothAll(float dt)
        {
            if (dt <= 0f) return;
            float posAlpha = SmoothingFactor(dt, smoothingSeconds);
            float velAlpha = SmoothingFactor(dt, velocitySmoothingSeconds);

            foreach (Participant p in participants)
            {
                // Recompute from the raw value every frame, so calibration changes apply immediately.
                p.RawFloorPosition = mapping.TrackingToFloor(p.TrackingPosition);
                Vector2 previous = p.FloorPosition;
                Vector2 next = Vector2.Lerp(previous, p.RawFloorPosition, posAlpha);
                p.FloorPosition = next;

                Vector2 instantVelocity = (next - previous) / dt;
                p.Velocity = Vector2.Lerp(p.Velocity, instantVelocity, velAlpha);
                p.Speed = p.Velocity.magnitude;
                p.DistanceTravelled += (next - previous).magnitude;
                UpdateDerived(p);
            }
        }

        /// <summary>
        /// How far (0..1) a smoothed value moves towards its target in one frame of <paramref name="dt"/> seconds, for a
        /// smoothing time of <paramref name="seconds"/>: 1 - e^(-dt / seconds). Two frames of dt/2 give exactly the same
        /// result as one frame of dt, which is what makes the smoothing independent of the frame rate. 0 seconds = 1 (no smoothing).
        /// </summary>
        public static float SmoothingFactor(float dt, float seconds)
        {
            if (seconds <= 0f) return 1f;
            if (dt <= 0f) return 0f;
            return 1f - Mathf.Exp(-dt / seconds);
        }

        /// <summary>Direction (unit vector, kept while standing still), normalized floor position and distance to the wall in metres.</summary>
        void UpdateDerived(Participant p)
        {
            if (p.Speed >= directionMinSpeed && p.Speed > 0f) p.Direction = p.Velocity / p.Speed;
            p.FloorNormalized = mapping.FloorToFloorNormalized(p.FloorPosition);
            p.DistanceToWall = mapping.WallZ - p.FloorPosition.y;
        }

        void Raise(Action<Participant> csharpEvent, ParticipantEvent unityEvent, Participant p)
        {
            try { csharpEvent?.Invoke(p); }
            catch (Exception e) { Debug.LogException(e, this); }
            try { unityEvent?.Invoke(p); }
            catch (Exception e) { Debug.LogException(e, this); }
        }
    }
}
