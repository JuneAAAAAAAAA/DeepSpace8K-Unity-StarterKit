// Deep Space 8K Unity Starter Kit — Example 09: Trails & Sparks
//
// WHAT YOU SEE
//   Floor: a fading trail behind each person, in the person's colour; small sparks fly off when they move fast.
//   Wall:  one line. The more the room moves, the higher and faster its waves get.
//
// WHAT YOU LEARN
//   Use movement itself as material: trails that remember the path, sparks that scale with speed,
//   and one shared value ("Energy" = everyone's speed added up) that drives the whole wall.
//   A TrailRenderer (a Unity component) draws the path of its object by itself; a ParticleSystem
//   (another Unity component) draws many small short-lived dots ("particles") cheaply.
//
// TRY CHANGING
//   * Inspector, "Parameters": "Trail Seconds" (length of the trail in seconds) and "Trail Width" (metres).
//     Set "Sparks Per Meter" to 0 to use only trails. Press Shift + 0: the walkers leave and the wave calms down.
//   * In EmitSpark(), change  Random.Range(0.08f, 0.16f)  to  Random.Range(0.2f, 0.4f) : big, soft sparks.
//   * In UpdateWave(), change  3.5f  to  1.5f : the wave moves down to 1.5 m above the floor.
//
// CHALLENGE
//   Make the wave's colour follow the energy: calm room = grey, busy room = cyan.
//   Hint: at the end of UpdateWave(), add  wave.startColor = wave.endColor = Color.Lerp(Color.gray, Color.cyan, level);
//   ("Lerp" mixes two values: level 0 gives the first colour, level 1 the second, 0.5 halfway between.)

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/09 Trails & Sparks")]
    public class E09_TrailsAndSparks : MonoBehaviour
    {
        [Header("Parameters")]
        [Tooltip("Trail length: how many seconds of walking the trail remembers.")]
        [Range(0.5f, 15f)] public float trailSeconds = 6f;
        [Tooltip("Trail width in metres.")]
        [Range(0.02f, 1f)] public float trailWidth = 0.12f;
        [Tooltip("Particle amount: sparks emitted per metre walked. 0 = no sparks.")]
        [Range(0f, 60f)] public float sparksPerMeter = 10f;
        [Tooltip("Everyone's speed added up (m/s) at which the wall wave is at full height. Lower = reacts to less movement.")]
        [Range(1f, 30f)] public float fullEnergy = 6f;

        [Header("More settings")]
        [Tooltip("Below this speed (m/s) no sparks are emitted.")]
        [Range(0f, 2f)] public float sparkMinSpeed = 0.4f;

        /// <summary>Everyone's speed added up, smoothed (m/s). Readable by other scripts.</summary>
        public float Energy { get; private set; }

        readonly Dictionary<int, TrailRenderer> trails = new Dictionary<int, TrailRenderer>(); // one trail per person (by id)
        ParticleSystem sparks;
        float sparkDebt; // sparks still to emit (fractions carry over to the next frame)

        const int WavePoints = 160;
        LineRenderer wave;
        readonly Vector3[] wavePositions = new Vector3[WavePoints];

        void Start()
        {
            ExampleSetup.Apply("09 · Trails = paths, sparks = speed, wall wave = the room's total energy.",
                KitPalette.WallBase, KitPalette.FloorBase);
            ExampleCaption.Show(transform, "09 · Trails & Sparks",
                "Trails show each path. Movement feeds the wave.",
                "Press Shift + 0: the wave calms down.");
            PersonTags.Create(transform); // the ring and number at everybody's feet

            sparks = ExampleSetup.CreateParticles(transform, "Sparks", Surface.Floor, 2000);
            wave = KitDraw.Line(transform, "Wave", KitPalette.Text, 0.03f, Surface.Wall, WavePoints);

            if (DeepSpace.MissingRig(this)) return; // no rig in this scene: one warning, no errors
            DeepSpace.Tracking.ParticipantExited += OnExited;
        }

        void OnDestroy()
        {
            if (DeepSpace.Tracking != null) DeepSpace.Tracking.ParticipantExited -= OnExited;
        }

        void OnExited(Participant p)
        {
            if (!trails.TryGetValue(p.Id, out TrailRenderer trail)) return;
            trail.autodestruct = true; // the trail fades out by itself, then its object is destroyed
            trails.Remove(p.Id);
        }

        void Update()
        {
            float total = 0f;
            foreach (Participant p in DeepSpace.Participants)
            {
                total += p.Speed;

                // TRAIL: just keep the TrailRenderer on the person; it draws the path by itself
                if (!trails.TryGetValue(p.Id, out TrailRenderer trail)) trails[p.Id] = trail = CreateTrail(p);
                trail.transform.position = p.WorldPosition + Vector3.up * 0.01f;
                trail.time = trailSeconds;
                trail.widthMultiplier = trailWidth;

                // SPARKS: a number per metre walked, so faster = more sparks per second
                if (p.Speed < sparkMinSpeed) continue;
                sparkDebt += p.Speed * Time.deltaTime * sparksPerMeter;
                for (; sparkDebt >= 1f; sparkDebt -= 1f) EmitSpark(p);
            }

            // THE SHARED VALUE: everyone's speed added up, smoothed so the wall does not flicker
            Energy = Mathf.Lerp(Energy, total, 1f - Mathf.Exp(-Time.deltaTime * 2f));
            UpdateWave();
        }

        TrailRenderer CreateTrail(Participant p)
        {
            var go = new GameObject($"Trail {p.Number}");
            go.layer = DeepSpaceRig.FloorLayer;
            go.transform.SetParent(transform, false);
            go.transform.position = p.WorldPosition;
            go.transform.rotation = KitDraw.SurfaceRotation(Surface.Floor);
            var trail = go.AddComponent<TrailRenderer>();
            trail.alignment = LineAlignment.TransformZ;           // the ribbon lies flat on the floor
            trail.sharedMaterial = KitDraw.Material(Color.white); // shared material: the colours below are vertex colours
            trail.startColor = p.Color;
            trail.endColor = KitPalette.WithAlpha(p.Color, 0f);   // fades towards the old end
            trail.minVertexDistance = 0.05f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return trail;
        }

        /// <summary>One small white spark (4 to 8 cm bright core): starts at the person and drifts off backwards and sideways.</summary>
        void EmitSpark(Participant p)
        {
            Vector2 sideways = new Vector2(-p.Direction.y, p.Direction.x) * Random.Range(-1f, 1f);
            Vector2 drift = (sideways - p.Direction * 0.5f) * Random.Range(0.2f, 0.8f); // m/s
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = p.WorldPosition + Vector3.up * 0.03f,
                velocity = new Vector3(drift.x, 0f, drift.y),
                startColor = KitPalette.WithAlpha(KitPalette.Text, Random.Range(0.5f, 1f)),
                // metres. A spark is a SOFT dot: only its inner half is clearly bright, so 8 cm here is
                // a bright core of about 4 cm. Smaller ones cannot be seen on the 16 m floor.
                startSize = Random.Range(0.08f, 0.16f),
                startLifetime = Random.Range(0.8f, 2f),     // seconds
            }, 1);
        }

        /// <summary>The wall wave: two sine waves added together. Energy makes it taller and faster.</summary>
        void UpdateWave()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            float level = Mathf.Clamp01(Energy / fullEnergy);   // 0 = still room, 1 = full energy
            float amplitude = 0.05f + level * 1.4f;             // metres
            float speed = 0.5f + level * 2.5f;

            for (int i = 0; i < WavePoints; i++)
            {
                float u = i / (WavePoints - 1f);                // 0 = left edge of the wall, 1 = right edge
                float y = 3.5f + amplitude * (Mathf.Sin(u * 9f + Time.time * speed) * 0.6f + Mathf.Sin(u * 23f - Time.time * speed * 1.7f) * 0.4f);
                wavePositions[i] = KitDraw.OnSurface(Surface.Wall, (u - 0.5f) * m.wallWidth, y);
            }
            wave.SetPositions(wavePositions);
        }
    }
}
