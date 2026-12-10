// Deep Space 8K Unity Starter Kit — Example 07: Connections
//
// WHAT YOU SEE
//   Floor: a line between every two people closer than "Connect Distance"; closer = thicker and brighter.
//   Wall:  the same network like a star map: a dot for each person, straight in front of them,
//          higher up the further they stand from the wall.
//
// WHAT YOU LEARN
//   Interaction BETWEEN people (collaborative pieces): measure the distance between every two people and
//   react to the ones who are close. Look at every pair (i, j) once, with two loops inside each other
//   ("loop" = repeat the same lines for every person in a list).
//   Pairs grow quickly: 10 people = 45 pairs, 30 people = 435 pairs. That is still cheap, but avoid slow work
//   per pair. Lines are created once and reused (a "pool"), never created and destroyed every frame.
//
// TRY CHANGING
//   * Inspector, "Parameters": drag "Connect Distance" (metres) and "Max Line Width"; pick a "Line Colour".
//   * In Update(), change  0.35f + 0.65f * closeness  to  closeness : lines now fade out completely at the limit.
//   * In WallPoint(), change  0.6f  to  0f : the star map becomes a flat row at 0.5 m height.
//
// CHALLENGE
//   When everybody on the floor is connected in pairs (2 people, 1 line; 3 people, 3 lines …), make the lines
//   turn gold. Hint: after the loops, compare  used  (the number of lines drawn) with
//   people.Count * (people.Count - 1) / 2  (the number of pairs).

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/07 Connections")]
    public class E07_Connections : MonoBehaviour
    {
        [Header("Parameters")]
        [Tooltip("People closer than this (metres) are connected.")]
        [Range(0.5f, 8f)] public float connectDistance = 3f;
        [Tooltip("Line width (m) for two people standing right next to each other.")]
        [Range(0.02f, 0.3f)] public float maxLineWidth = 0.08f;
        [Tooltip("Colour of the lines (on the floor and on the wall). Lines of people far apart are more see-through.")]
        public Color lineColour = KitPalette.Text;

        // pools: objects are created the first time they are needed, then reused
        readonly List<LineRenderer> floorLines = new List<LineRenderer>();
        readonly List<LineRenderer> wallLines = new List<LineRenderer>();
        readonly List<MeshRenderer> wallDots = new List<MeshRenderer>();

        Transform caption;          // the three lines on the wall
        float captionDistance;      // the Connect Distance written in the caption (metres, rounded to 0.1)

        void Start()
        {
            ExampleSetup.Apply("07 · A line between every two people closer than connectDistance.",
                KitPalette.WallBase, KitPalette.FloorBase);
            ShowCaption();
            PersonTags.Create(transform); // the ring and number at everybody's feet
        }

        /// <summary>
        /// Writes the caption with the current Connect Distance. Update() calls it again when you drag
        /// "Connect Distance" in the Inspector, so the number on the wall always matches the lines.
        /// </summary>
        void ShowCaption()
        {
            if (caption != null) Destroy(caption.gameObject);
            captionDistance = Mathf.Round(connectDistance * 10f) / 10f;
            caption = ExampleCaption.Show(transform, "07 · Connections",
                $"A line joins people closer than {captionDistance:0.#} m.",
                "Move the mouse near another person.");
        }

        void Update()
        {
            // Connect Distance was changed in the Inspector: write the new number on the wall
            if (Mathf.Round(connectDistance * 10f) / 10f != captionDistance) ShowCaption();

            IReadOnlyList<Participant> people = DeepSpace.Participants;
            // EVERY PAIR ONCE: j starts after i, so (1, 2) is checked but (2, 1) is not
            int used = 0;
            for (int i = 0; i < people.Count; i++)
                for (int j = i + 1; j < people.Count; j++)
                {
                    float distance = people[i].DistanceTo(people[j]);
                    if (distance > connectDistance) continue;

                    float closeness = 1f - distance / connectDistance;   // 1 = touching, 0 = at the limit
                    float width = Mathf.Lerp(0.015f, maxLineWidth, closeness);
                    Color color = KitPalette.WithAlpha(lineColour, lineColour.a * (0.35f + 0.65f * closeness));

                    // floor: straight between the two people. wall: between their two points on the star map.
                    ShowLine(floorLines, used, Surface.Floor, width, color,
                        people[i].WorldPosition + Vector3.up * 0.02f, people[j].WorldPosition + Vector3.up * 0.02f);
                    ShowLine(wallLines, used, Surface.Wall, width, color,
                        WallPoint(people[i]), WallPoint(people[j]));
                    used++;
                }
            HideFrom(floorLines, used);
            HideFrom(wallLines, used);

            // wall: one dot per person, in the person's colour
            for (int i = 0; i < people.Count; i++)
            {
                if (wallDots.Count <= i) wallDots.Add(KitDraw.Disc(transform, "wall dot", 0.12f, Color.white, Surface.Wall, 24));
                wallDots[i].enabled = true;
                wallDots[i].transform.position = WallPoint(people[i]) + KitDraw.Lift(Surface.Wall, 10f); // 1 cm in front of the lines
                KitDraw.SetColor(wallDots[i], people[i].Color);
            }
            for (int i = people.Count; i < wallDots.Count; i++) wallDots[i].enabled = false;
        }

        /// <summary>
        /// Where a person appears on the wall's star map: straight in front of them, and higher the further they are
        /// from the wall (0.6 m up per metre, starting 0.5 m above the floor edge, so the map stays below the title).
        /// </summary>
        static Vector3 WallPoint(Participant p) =>
            DeepSpace.Mapping.FloorToWallAbove(p.FloorPosition, 0.5f + p.DistanceToWall * 0.6f);

        // ---------------------------------------------------------------- drawing (pooled lines)

        /// <summary>Shows line number <paramref name="index"/> of a pool between two world positions; creates it if the pool is too small.</summary>
        void ShowLine(List<LineRenderer> pool, int index, Surface surface, float width, Color color, Vector3 from, Vector3 to)
        {
            if (pool.Count <= index) pool.Add(KitDraw.Line(transform, "link", color, width, surface));
            LineRenderer line = pool[index];
            line.enabled = true;
            line.widthMultiplier = width;
            line.startColor = line.endColor = color;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
        }

        /// <summary>Hides the lines of a pool that are not needed this frame.</summary>
        static void HideFrom(List<LineRenderer> pool, int firstUnused)
        {
            for (int i = firstUnused; i < pool.Count; i++) pool[i].enabled = false;
        }
    }
}
