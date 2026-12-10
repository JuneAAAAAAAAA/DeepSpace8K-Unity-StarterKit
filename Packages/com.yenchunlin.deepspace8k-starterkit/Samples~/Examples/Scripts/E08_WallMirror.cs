// Deep Space 8K Unity Starter Kit — Example 08: Wall Mirror (floor -> wall)
//
// WHAT YOU SEE
//   Floor: each person's ring, and a line from the person straight to the wall.
//   Wall:  the line continues up the wall to the person's twin: the same ring and number.
//
// WHAT YOU LEARN
//   How to connect the two surfaces: turn a position on the floor into a position on the wall.
//   DeepSpace.Mapping (the kit's coordinate converter) offers two ways:
//     Unfolded - imagine the floor folded up onto the wall: close to the wall = low, far away = high.
//                In the Deep Space (floor 9 m deep, wall 9 m high) 1 m further from the wall = 1 m higher.
//     Above    - the point on the wall straight in front of the person, at a fixed height
//                (people "carry" their twin along the wall as they walk sideways).
//   In both, the position along the wall (x) is the person's x on the floor.
//
// TRY CHANGING
//   * Press M (or change "Mode" in the Inspector, "Parameters") while playing. Walk towards the wall and away.
//   * In Above mode, raise "Height From Speed": walking faster lifts the twin. Drag "Twin Radius" (metres).
//   * In Update(), change  Time.deltaTime * 8f  to  Time.deltaTime * 1f : the twin now glides slowly after you.
//
// CHALLENGE
//   Make a third mode "Opposite" where the twin appears on the OTHER side of the wall (person on the left ->
//   twin on the right). Hint: add Opposite to the Mode list; in Update(), use
//   m.FloorToWallUnfolded(new Vector2(-p.FloorPosition.x, p.FloorPosition.y)) for it.

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/08 Wall Mirror")]
    public class E08_WallMirror : MonoBehaviour
    {
        public enum Mode { Unfolded, Above }

        [Header("Parameters")]
        [Tooltip("Unfolded: distance from the wall becomes height. Above: fixed height, straight in front of the person.")]
        public Mode mode = Mode.Unfolded;
        [Tooltip("Height on the wall (m) in Above mode.")]
        [Range(0.5f, 8.5f)] public float aboveHeight = 3f;
        [Tooltip("In Above mode, add this many metres of height per m/s of speed.")]
        [Range(0f, 4f)] public float heightFromSpeed = 1f;
        [Tooltip("Size of the twin's ring on the wall: its radius in metres.")]
        [Range(0.1f, 2f)] public float twinRadius = PersonTags.RingRadius;

        [Header("More settings")]
        [Tooltip("Key that switches between the two modes while playing.")]
        public KeyCode switchKey = KeyCode.M;

        /// <summary>Everything drawn for one person.</summary>
        class View
        {
            public Transform root, twin;            // twin = the ring on the wall
            public LineRenderer floorLine, wallLine;
            public float height;                    // current height of the twin on the wall, metres
        }

        readonly Dictionary<int, View> views = new Dictionary<int, View>();

        void Start()
        {
            ExampleSetup.Apply("08 · Floor to wall. Unfolded: distance from the wall = height. Above: straight in front. M switches.",
                KitPalette.WallBase, KitPalette.FloorBase);
            ExampleCaption.Show(transform, "08 · Wall Mirror",
                "Walking back lifts the twin on the wall.",
                "Press M for another mirror.");
            PersonTags.Create(transform); // the ring and number at everybody's feet

            if (DeepSpace.MissingRig(this)) return; // no rig in this scene: one warning, no errors
            DeepSpace.Tracking.ParticipantExited += OnExited;
        }

        void OnDestroy()
        {
            if (DeepSpace.Tracking != null) DeepSpace.Tracking.ParticipantExited -= OnExited;
        }

        void OnExited(Participant p)
        {
            if (!views.TryGetValue(p.Id, out View v)) return;
            Destroy(v.root.gameObject);
            views.Remove(p.Id);
        }

        void Update()
        {
            if (Input.GetKeyDown(switchKey)) mode = mode == Mode.Unfolded ? Mode.Above : Mode.Unfolded;

            DeepSpaceMapping m = DeepSpace.Mapping;
            foreach (Participant p in DeepSpace.Participants)
            {
                if (!views.TryGetValue(p.Id, out View v)) views[p.Id] = v = Create(p);

                // THE MAPPING: floor position (metres) -> point on the wall (world space)
                Vector3 target = mode == Mode.Unfolded
                    ? m.FloorToWallUnfolded(p.FloorPosition)
                    : m.FloorToWallAbove(p.FloorPosition, aboveHeight + p.Speed * heightFromSpeed);

                // ease the height a little, so that switching the mode glides instead of jumping
                v.height = Mathf.Lerp(v.height, target.y, 1f - Mathf.Exp(-Time.deltaTime * 8f));
                Vector3 onWall = new Vector3(target.x, v.height, m.WallZ);
                v.twin.position = onWall + KitDraw.Lift(Surface.Wall, 10f);
                PersonTags.SetRadius(v.twin, twinRadius, Surface.Wall); // "Parameters", applied every frame

                // floor: a line from the edge of the person's ring straight to the wall edge of the floor (z = +4.5 m) …
                Vector3 lift = Vector3.up * 0.02f;
                float lineStartZ = Mathf.Min(p.WorldPosition.z + PersonTags.RingRadius, m.WallZ);
                v.floorLine.SetPosition(0, new Vector3(p.WorldPosition.x, 0f, lineStartZ) + lift);
                v.floorLine.SetPosition(1, new Vector3(p.WorldPosition.x, 0f, m.WallZ) + lift);
                // … wall: and on from the bottom of the wall (y = 0) up to the twin's ring
                v.wallLine.SetPosition(0, new Vector3(onWall.x, 0f, m.WallZ));
                v.wallLine.SetPosition(1, new Vector3(onWall.x, Mathf.Max(0f, v.height - twinRadius), m.WallZ));
            }
        }

        View Create(Participant p)
        {
            var v = new View { root = new GameObject($"Mirror {p.Number}").transform };
            v.root.SetParent(transform, false);
            Color lineColor = KitPalette.WithAlpha(p.Color, 0.7f);
            v.floorLine = KitDraw.Line(v.root, "to the wall", lineColor, 0.03f, Surface.Floor);
            v.wallLine = KitDraw.Line(v.root, "up the wall", lineColor, 0.03f, Surface.Wall);
            v.twin = PersonTags.Marker(v.root, p, Surface.Wall);
            v.height = DeepSpace.Mapping.FloorToWallUnfolded(p.FloorPosition).y;
            return v;
        }
    }
}
