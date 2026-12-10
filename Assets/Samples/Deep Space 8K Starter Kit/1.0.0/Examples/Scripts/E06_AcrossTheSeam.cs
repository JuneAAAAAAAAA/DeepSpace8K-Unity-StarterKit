// Deep Space 8K Unity Starter Kit — Example 06: Across the Seam
//
// WHAT YOU SEE
//   Wall:  above every person, light runs down the wall: a thin line of light with beads sliding down it, faster and faster.
//   Floor: at the bottom of the wall the same beam runs on across the floor, slows down and reaches the person's
//          feet, where it gathers in a soft glow that sends out rings. Walking on leaves the old glow behind to fade; when the
//          person leaves, the last of the light runs down and the glow fades away.
//
// WHAT YOU LEARN
//   Wall and floor are not two separate pictures: they are two cameras looking at ONE 3D world (1 unit = 1 m).
//     the wall  = the plane z = 4.5 m   (x = right, y = height above the floor)
//     the floor = the plane y = 0       (x = right, z = towards the wall)
//   The two planes meet in one line, the SEAM: the bottom edge of the wall picture is the top edge of the floor picture.
//   So one object can travel from one picture into the other. Each bead here is ONE GameObject on the Default layer,
//   which both cameras draw, and it only knows how many metres it has run. PointOnPath() turns that into a 3D point:
//     the first 9 m (the wall's height)   (x, 9 - run, 4.5)                       straight down the wall
//     everything after that               from the seam (x, 0, 4.5) towards the feet (x, 0, z), on the floor
//   The wall camera shows the bead while it is on the wall, the floor camera once it is on the floor.
//   Nothing is copied or converted from one picture to the other.
//
// TRY CHANGING  (select "Example" in the Hierarchy; the values are in the Inspector under "Parameters")
//   * "Gravity" 2: slow, heavy beads. "Gravity" 20: a fast beam (Earth is 9.8). Also works while playing.
//   * "Bead Rate" 16: many beads on the beam. "Bead Rate" 1: only a few.
//   * "Glow Size" 2 and "Fade Seconds" 12: walking leaves a long trail of glows.
//   * In PointOnPath(), change  Vector3.MoveTowards(seam, feet, onFloor)  to  seam + Vector3.back * onFloor :
//     the light now runs straight away from the wall and no longer finds the person.
//
// CHALLENGE
//   Make the light run down the wall at a slant, so it reaches the seam 2 m to the right of the person.
//   Hint: in PointOnPath(), add  2f * run / wallHeight  to x on the wall, and start the floor part at x + 2f.
//   Check the picture: the two parts must still meet at the seam.

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/06 Across the Seam")]
    public class E06_AcrossTheSeam : MonoBehaviour
    {
        [Header("Parameters")]
        [Tooltip("Beads per second that slide down the beam above each person.")]
        [Range(1f, 16f)] public float beadRate = 4f;

        [Tooltip("How quickly the light speeds up on the wall, in metres per second per second. Earth is 9.8; lower = slower and easier to follow.")]
        [Range(1f, 20f)] public float gravity = 6f;

        [Tooltip("Radius of a full glow at a person's feet, in metres.")]
        [Range(0.3f, 2.5f)] public float glowSize = 1.1f;

        [Tooltip("Seconds a glow takes to fade after the person has walked on or left.")]
        [Range(0.5f, 15f)] public float fadeSeconds = 4f;

        [Tooltip("Ticked: the glows and pulses take a little of each person's colour. Unticked: everything stays white.")]
        public bool useEachPersonsColour = true;

        // ---- sizes in metres, speeds in metres per second
        const float BeadWidth = 0.13f;
        const float LineWidth = 0.06f;
        const float StartSpeed = 1f;       // speed of the light at the top of the wall
        const float FloorSpeed = 1.6f;     // on the floor the light slows down to this speed ...
        const float FloorBraking = 2.5f;   // ... this quickly (higher = sooner)
        const float PointsPerSecond = 16f; // points that shape the beam line (more than beads: a smooth curve)
        const float SecondsForFullGlow = 4f;
        const float PulseSeconds = 1.6f;   // how long one pulse takes to spread out and disappear
        const float PulseEvery = 0.55f;    // seconds between two pulses of the same glow
        // Limits for a full room (30 people). Above them, new beads and pulses are skipped, so the frame rate holds.
        const int MaxBeads = 600;
        const int MaxGlows = 90;
        const int MaxPulses = 120;

        /// <summary>
        /// One small amount of light on its way. It only knows its x and how far it has run along its path (see
        /// PointOnPath). Most of them are invisible and only shape the beam line; a few carry a lit 3D bead (body).
        /// </summary>
        class Bit
        {
            public float x;          // metres right of the centre, where it started at the top of the wall
            public float run;        // metres travelled from the top of the wall (down the wall, then along the floor)
            public float speed;      // metres per second along the path
            public Vector3 position; // where it is now, in world metres
            public Transform bead;   // the visible bead, or null
        }

        /// <summary>Everything that runs down for one person.</summary>
        class Beam
        {
            public Color colour;
            public Vector2 feet;           // floor metres (x = right, y = towards the wall): where the light runs to
            public bool personLeft;        // no new light starts; the beam is removed when the last bit has arrived
            public float pointsOwed, beadsOwed; // fractions carried over from frame to frame
            public readonly List<Bit> bits = new List<Bit>(); // oldest (furthest along) first
            public LineRenderer wallLine, floorLine;
            public Transform corner;       // a flat 3D shape lying ON the seam, where the beam turns the corner
            public Glow glow;              // the glow at the feet that is still growing, or null
        }

        /// <summary>A glow on the floor. It stays where it was made; once no light reaches it, it fades.</summary>
        class Glow
        {
            public MeshRenderer disc;
            public Vector2 centre;         // floor metres
            public Color colour;
            public float gathered;         // seconds of light that have arrived
            public float radius;           // metres, spreads towards the size the light gives
            public float fading = -1f;     // seconds since it started to fade; -1 = still growing
            public float nextPulse;        // Time.time of the next allowed pulse
        }

        /// <summary>A thin ring that spreads out from where the light lands.</summary>
        class Pulse
        {
            public MeshRenderer ring;
            public Vector2 centre;
            public float age = PulseSeconds; // seconds; PulseSeconds or more = free to reuse
            public float size;                // final radius in metres
            public Color colour;
        }

        // One beam per person, by Participant.Id.
        readonly Dictionary<int, Beam> beams = new Dictionary<int, Beam>();
        readonly List<Glow> glows = new List<Glow>();
        readonly List<Pulse> pulses = new List<Pulse>();
        readonly Stack<Transform> spareBeads = new Stack<Transform>();      // beads that arrived, kept for reuse
        readonly HashSet<int> presentIds = new HashSet<int>();
        readonly List<int> finishedIds = new List<int>();
        readonly List<Vector3> points = new List<Vector3>();
        Material beadMaterial;
        int beadCount;

        void Start()
        {
            ExampleSetup.Apply("06 · One 3D world, two cameras: the light runs down the wall, across the seam and along the floor.",
                KitPalette.WallBase, KitPalette.FloorBase);
            ExampleCaption.Show(transform, "06 · Across the Seam",
                "Light runs down the wall and across the floor to each person.",
                "Stand still, then walk sideways.");
            // The ring and number at everybody's feet. backing: false = outline only, so the glow shows inside the ring.
            PersonTags.Create(transform, backing: false);

            // The beads are lit 3D shapes: one light from the top left, in front of the wall, and a little light from
            // everywhere (ambient), so their dark side stays visible against the black background.
            RenderSettings.ambientLight = new Color(0.25f, 0.25f, 0.27f);
            Light sun = new GameObject("Light").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(35f, 25f, 0f); // shines down, towards the wall (+Z), a little to the right
            sun.intensity = 1f;
            sun.shadows = LightShadows.None;
            beadMaterial = new Material(Shader.Find("Legacy Shaders/Diffuse")) { color = Color.white, name = "Bead" };
        }

        void OnDestroy()
        {
            if (beadMaterial != null) Destroy(beadMaterial);
        }

        // ================================================================ THE ONE IDEA: a path over the seam

        /// <summary>
        /// The point that is <paramref name="run"/> metres along the light's path, in world metres.
        /// The path starts at the top of the wall at <paramref name="x"/>, goes straight down to the seam,
        /// and then across the floor to <paramref name="feetOnFloor"/> (floor metres: x = right, y = towards the wall).
        /// </summary>
        Vector3 PointOnPath(float x, float run, Vector2 feetOnFloor)
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            float wallHeight = m.wallHeight; // 9 m

            // ON THE WALL: x stays the same, the height goes down from 9 m to 0. The wall is at z = WallZ (4.5 m).
            if (run < wallHeight) return new Vector3(x, wallHeight - run, m.WallZ);

            // ON THE FLOOR: the seam is where wall and floor meet (height 0, z = WallZ). From there the light runs
            // the rest of the way towards the feet. MoveTowards: "go this many metres from a towards b, but not past b".
            Vector3 seam = new Vector3(x, 0f, m.WallZ);
            Vector3 feet = new Vector3(feetOnFloor.x, 0f, feetOnFloor.y);
            float onFloor = run - wallHeight;
            return Vector3.MoveTowards(seam, feet, onFloor);
        }

        /// <summary>
        /// The whole length of a path in metres: down the wall, then from the seam to the person's ring. The light stops
        /// at the edge of the ring (PersonTags.RingRadius before the feet), so the number in the ring stays readable.
        /// </summary>
        float PathLength(float x, Vector2 feetOnFloor)
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            float seamToFeet = Vector2.Distance(new Vector2(x, m.WallZ), feetOnFloor);
            return m.wallHeight + Mathf.Max(0f, seamToFeet - PersonTags.RingRadius);
        }

        /// <summary>
        /// Half a bead BEHIND the wall or BELOW the floor: the beads touch the surface from behind, like marbles under glass,
        /// so the wall text (6 cm in front of the wall) stays on top. The cameras are orthographic (flat), so this does
        /// not change where anything appears in the picture.
        /// </summary>
        static Vector3 BehindTheSurface(bool onWall) => (onWall ? Vector3.forward : Vector3.down) * (BeadWidth * 0.5f);

        // ================================================================ every frame

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f); // one slow frame must not make the light jump

            // everybody on the floor has a beam; people who left let their beam run out
            presentIds.Clear();
            foreach (Participant p in DeepSpace.Participants)
            {
                presentIds.Add(p.Id);
                if (!beams.TryGetValue(p.Id, out Beam beam)) beams[p.Id] = beam = CreateBeam();
                beam.feet = p.FloorPosition;
                beam.colour = useEachPersonsColour ? Color.Lerp(Color.white, p.Color, 0.35f) : Color.white;
            }

            finishedIds.Clear();
            foreach (KeyValuePair<int, Beam> entry in beams)
            {
                Beam beam = entry.Value;
                if (!presentIds.Contains(entry.Key)) beam.personLeft = true;
                UpdateBeam(beam, dt);
                if (beam.personLeft && beam.bits.Count == 0) finishedIds.Add(entry.Key);
            }
            foreach (int id in finishedIds)
            {
                Beam beam = beams[id];
                if (beam.glow != null) beam.glow.fading = 0f; // no light reaches it any more: it starts to fade
                Destroy(beam.wallLine.gameObject);
                Destroy(beam.floorLine.gameObject);
                Destroy(beam.corner.gameObject);
                beams.Remove(id);
            }

            UpdateGlows(dt);
            UpdatePulses(dt);
        }

        void UpdateBeam(Beam beam, float dt)
        {
            // 1. new light at the top of the wall, straight above the person: points for the beam line, and now and
            //    then one of them carries a visible bead
            if (!beam.personLeft)
            {
                beam.pointsOwed += PointsPerSecond * dt;
                beam.beadsOwed += beadRate * dt;
                while (beam.pointsOwed >= 1f)
                {
                    beam.pointsOwed -= 1f;
                    bool withBead = beam.beadsOwed >= 1f && beadCount < MaxBeads;
                    if (withBead) beam.beadsOwed -= 1f;
                    beam.bits.Add(NewBit(beam.feet.x, withBead));
                }
                beam.beadsOwed = Mathf.Min(beam.beadsOwed, 1f); // a rate above PointsPerSecond is not saved up
            }

            // 2. the person walked out of their glow: leave it behind to fade (a new one starts where the light lands)
            if (beam.glow != null && !beam.personLeft &&
                Vector2.Distance(beam.feet, beam.glow.centre) > Mathf.Max(0.5f, beam.glow.radius * 0.9f))
            {
                beam.glow.fading = 0f;
                beam.glow = null;
            }

            // 3. move everything along the path; what reaches the feet goes into the glow
            for (int i = beam.bits.Count - 1; i >= 0; i--)
            {
                Bit bit = beam.bits[i];
                if (Move(bit, beam, dt)) continue;
                beam.bits.RemoveAt(i);
                if (bit.bead != null)
                {
                    bit.bead.gameObject.SetActive(false);
                    spareBeads.Push(bit.bead);
                    beadCount--;
                }
                Arrive(beam);
            }

            DrawBeam(beam);
        }

        /// <summary>
        /// Moves one bit of light along its path for <paramref name="dt"/> seconds (and its bead, if it has one).
        /// Returns false when it has reached the feet.
        /// </summary>
        bool Move(Bit bit, Beam beam, float dt)
        {
            float wallHeight = DeepSpace.Mapping.wallHeight;
            if (bit.run < wallHeight) bit.speed += gravity * dt;                     // falling: faster and faster
            else bit.speed = Mathf.Lerp(bit.speed, FloorSpeed, FloorBraking * dt);   // on the floor: slowing down
            bit.run += bit.speed * dt;

            float left = PathLength(bit.x, beam.feet) - bit.run; // metres still to go
            if (left <= 0f) return false;

            Vector3 before = bit.position;
            bit.position = PointOnPath(bit.x, bit.run, beam.feet) + BehindTheSurface(bit.run < wallHeight);
            if (bit.bead == null) return true;

            // the bead: pointed along its way, longer the faster it goes, smaller in the last half metre (it joins the glow)
            Vector3 direction = bit.position - before;
            if (direction.sqrMagnitude > 1e-8f) bit.bead.rotation = Quaternion.FromToRotation(Vector3.up, direction);
            float width = BeadWidth * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(left / 0.5f));
            float length = width * (1f + bit.speed * 0.25f);
            bit.bead.position = bit.position;
            bit.bead.localScale = new Vector3(width, length * 0.5f, width); // a Unity capsule is 2 units long
            return true;
        }

        /// <summary>Light arrived at the feet: it feeds the glow there (or starts a new glow) and may start a pulse.</summary>
        void Arrive(Beam beam)
        {
            if (beam.glow == null) beam.glow = NewGlow(beam.feet, beam.colour);
            Glow glow = beam.glow;
            glow.gathered += 1f / PointsPerSecond;
            glow.colour = beam.colour;
            if (Time.time >= glow.nextPulse)
            {
                glow.nextPulse = Time.time + PulseEvery;
                NewPulse(beam.feet, Mathf.Max(0.5f, glow.radius * 1.15f), beam.colour);
            }
        }

        /// <summary>
        /// The line that joins all bits of one beam: one line on the wall (down to the seam) and one on the floor
        /// (from the seam on). Two lines, because a flat line faces one camera: the wall line faces the wall camera,
        /// the floor line faces up.
        /// </summary>
        void DrawBeam(Beam beam)
        {
            float wallHeight = DeepSpace.Mapping.wallHeight;

            // wall: from the newest bit (at the top) down through every bit that is still on the wall
            points.Clear();
            int i = beam.bits.Count - 1;
            for (; i >= 0 && beam.bits[i].run < wallHeight; i--) points.Add(beam.bits[i].position);
            bool someOnFloor = i >= 0;
            bool beamComesDown = points.Count > 0;
            Vector3 seam = Vector3.zero;
            if (beamComesDown && someOnFloor)
            {
                seam = PointOnPath(beam.bits[i + 1].x, wallHeight, beam.feet); // the seam below the lowest bit on the wall
                points.Add(seam + BehindTheSurface(true));
            }
            SetLine(beam.wallLine, points);

            // floor: from the seam (if the beam still comes down the wall) through every bit on the floor
            points.Clear();
            if (beamComesDown && someOnFloor) points.Add(seam + BehindTheSurface(false));
            for (; i >= 0; i--) points.Add(beam.bits[i].position);
            SetLine(beam.floorLine, points);

            // The corner: ONE object whose centre is exactly on the seam. The wall camera shows its upper half at the
            // bottom of the wall, the floor camera its other half at the top of the floor.
            beam.corner.gameObject.SetActive(beamComesDown && someOnFloor);
            beam.corner.position = seam;
        }

        static void SetLine(LineRenderer line, List<Vector3> linePoints)
        {
            line.positionCount = linePoints.Count >= 2 ? linePoints.Count : 0;
            for (int k = 0; k < line.positionCount; k++) line.SetPosition(k, linePoints[k]);
        }

        void UpdateGlows(float dt)
        {
            for (int i = glows.Count - 1; i >= 0; i--)
            {
                Glow glow = glows[i];
                float alpha = 1f;
                if (glow.fading < 0f)
                {
                    // growing: the area grows with the light, so the radius grows with its square root
                    float target = glowSize * Mathf.Sqrt(Mathf.Min(1f, glow.gathered / SecondsForFullGlow));
                    glow.radius = Mathf.Lerp(glow.radius, target, 1.5f * dt);
                }
                else
                {
                    // fading: it keeps spreading a little and gets thinner
                    glow.fading += dt;
                    glow.radius += 0.06f * dt;
                    alpha = 1f - glow.fading / fadeSeconds;
                    if (alpha <= 0f) { Destroy(glow.disc.gameObject); glows.RemoveAt(i); continue; }
                }
                // the soft picture fades out towards its edge: it is drawn a bit bigger than the radius
                float size = Mathf.Max(0.01f, glow.radius * 2.6f);
                glow.disc.transform.localScale = new Vector3(size, size, 1f);
                KitDraw.SetColor(glow.disc, KitPalette.WithAlpha(glow.colour, 0.6f * alpha));
            }
        }

        void UpdatePulses(float dt)
        {
            foreach (Pulse r in pulses)
            {
                if (r.age >= PulseSeconds) continue;
                r.age += dt;
                float t = Mathf.Clamp01(r.age / PulseSeconds);   // 0 = just started … 1 = gone
                float radius = Mathf.Lerp(0.15f, r.size, 1f - (1f - t) * (1f - t)); // fast at first, then slower
                r.ring.transform.position = KitDraw.OnSurface(Surface.Floor, r.centre.x, r.centre.y, 4f);
                r.ring.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
                KitDraw.SetColor(r.ring, KitPalette.WithAlpha(r.colour, 0.4f * (1f - t)));
                r.ring.enabled = r.age < PulseSeconds;
            }
        }

        // ================================================================ making things (and reusing them)

        Beam CreateBeam()
        {
            var beam = new Beam();
            Color lineColour = KitPalette.WithAlpha(Color.white, 0.6f);
            beam.wallLine = KitDraw.Line(transform, "Beam (wall)", lineColour, LineWidth, Surface.Wall, 0);
            beam.floorLine = KitDraw.Line(transform, "Beam (floor)", lineColour, LineWidth, Surface.Floor, 0);
            beam.corner = NewShape(PrimitiveType.Sphere, "Corner");
            beam.corner.localScale = new Vector3(0.42f, 0.16f, 0.16f); // metres: wide and flat, the light spreads where it lands
            beam.corner.gameObject.SetActive(false);
            return beam;
        }

        /// <summary>A lit 3D shape (white, matte) without a collider, on the Default layer: BOTH cameras draw it.</summary>
        Transform NewShape(PrimitiveType type, string name)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            Destroy(shape.GetComponent<Collider>()); // nothing bumps into it
            shape.transform.SetParent(transform, false);
            Renderer r = shape.GetComponent<Renderer>();
            r.sharedMaterial = beadMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return shape.transform;
        }

        Bit NewBit(float x, bool withBead)
        {
            var bit = new Bit { x = x, run = 0f, speed = StartSpeed };
            bit.position = PointOnPath(x, 0f, Vector2.zero) + BehindTheSurface(true);
            if (!withBead) return bit;

            bit.bead = spareBeads.Count > 0 ? spareBeads.Pop() : NewShape(PrimitiveType.Capsule, "Bead");
            bit.bead.gameObject.SetActive(true);
            bit.bead.position = bit.position;
            bit.bead.localScale = Vector3.zero; // Move gives it its size in the same frame
            beadCount++;
            return bit;
        }

        Glow NewGlow(Vector2 centre, Color colour)
        {
            if (glows.Count >= MaxGlows) { Destroy(glows[0].disc.gameObject); glows.RemoveAt(0); } // the oldest one goes
            var glow = new Glow { centre = centre, colour = colour, radius = 0.15f };
            // a square with a soft round picture on it (ExampleSetup.SoftMaterial): bright in the middle, soft at the edge
            glow.disc = KitDraw.Rect(transform, "Glow", Vector2.one, Color.clear, Surface.Floor);
            glow.disc.sharedMaterial = ExampleSetup.SoftMaterial;
            glow.disc.transform.position = KitDraw.OnSurface(Surface.Floor, centre.x, centre.y, 2f);
            glows.Add(glow);
            return glow;
        }

        void NewPulse(Vector2 centre, float size, Color colour)
        {
            Pulse free = pulses.Find(r => r.age >= PulseSeconds);
            if (free == null)
            {
                if (pulses.Count >= MaxPulses) return; // the room is very full: skip this pulse
                free = new Pulse { ring = KitDraw.Ring(transform, "Pulse", 0.5f, 0.012f, Color.clear, Surface.Floor, 96) };
                pulses.Add(free);
            }
            free.centre = centre;
            free.size = size;
            free.colour = colour;
            free.age = 0f;
            free.ring.enabled = true;
        }
    }
}
